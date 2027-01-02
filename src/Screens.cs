using System.Collections.ObjectModel;
using System.ComponentModel;
namespace Dimmer;

/// One screen's dimmer. Setting Level changes the real screen.
public sealed class Screen : ISlider, IDisposable
{
    readonly Display display;
    readonly Overlay overlay;
    readonly LatestWins? writer;
    readonly Action changed;
    int level, backlight;

    public Screen(Display display, int? saved, Action changed)
    {
        (this.display, this.changed, backlight) = (display, changed, display.Level);
        // A backlight knows its own level. The saved one only adds what it can't know, which is how far below its lowest it was.
        if (display.Backend is { } backend) { writer = new(backend.Write); level = saved is { } s && Curve.Backlight(s) == backlight ? s : Curve.LevelForBacklight(backlight); }
        else level = saved ?? 100;
        overlay = new(display.Bounds);
        Darken();
    }

    public Display Display => display;
    public string Name => display.Name;
    public string Device => display.Device;
    public string Method => display.Backend is not { } backend ? "Software" : level < Curve.BacklightFloor ? "Extra dark" : backend.Method;
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Level
    {
        get => level;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (value == level) return;
            Show(value);
            if (writer != null && Curve.Backlight(value) != backlight) writer.Post(backlight = Curve.Backlight(value));
            changed();
        }
    }

    void Show(int value)
    {
        level = value;
        Darken();
        PropertyChanged?.Invoke(this, new(nameof(Level)));
        PropertyChanged?.Invoke(this, new(nameof(Method)));
    }

    void Darken() => overlay.Darken(display.Backend == null ? Curve.SafeOpacity(level) : Curve.ExtraDark(level));

    /// Picks up changes made elsewhere, such as with the monitor's own buttons. False if the screen is busy or doesn't answer.
    public async Task<bool> Reread()
    {
        if (display.Backend is not { } backend) return true;
        if (writer!.Busy) return false;
        int before = level;
        int? now = await Task.Run(backend.Read);
        if (now is not { } n || level != before || writer.Busy) return false;
        if (n != backlight) { backlight = n; Show(Curve.LevelForBacklight(n)); }
        return true;
    }

    public void BringBackOnTop() => overlay.BringBackOnTop();
    public void Dispose() { overlay.Dispose(); display.Backend?.Dispose(); }
}

/// All connected screens. Remembers their levels, and switches them between day and night.
public sealed class ScreenList
{
    readonly Settings settings;
    readonly System.Windows.Threading.DispatcherTimer saveSoon = new() { Interval = TimeSpan.FromSeconds(1) };
    bool finding, findAgain, following, followAgain;

    public List<Screen> All { get; private set; } = [];
    /// One slider per screen, and one for all of them if there are several.
    public ObservableCollection<ISlider> Sliders { get; } = [];

    public ScreenList(Settings settings) { this.settings = settings; saveSoon.Tick += (_, _) => Save(); }

    public async Task Refresh()
    {
        if (finding) { findAgain = true; return; }
        finding = true;
        try
        {
            do
            {
                findAgain = false;
                Use(await Task.Run(Displays.Find));
            } while (findAgain);
        }
        finally { finding = false; }
        await FollowClock();
    }

    public void Use(IEnumerable<Display> found)
    {
        var old = All;
        foreach (var s in old) settings.Remember(s.Display, s.Level); // a change from the last second isn't saved yet
        All = [.. found.Select(d => new Screen(d, settings.LevelOf(d), Changed))];
        foreach (var s in old) s.Dispose(); // after the new overlays are up, so a dimmed screen doesn't flash bright
        Sliders.Clear();
        foreach (var s in All) Sliders.Add(s);
        if (All.Count > 1) Sliders.Add(new AllScreens(All));
    }

    /// Call now and then.
    public async Task Tick()
    {
        if (All.Any(s => settings.MayWakeUp(s.Display)))
        {
            var found = await Task.Run(Displays.Find);
            bool awake = found.Any(d => d.Backend != null && All.Any(s => s.Display.Path == d.Path && settings.MayWakeUp(s.Display)));
            foreach (var d in found) d.Backend?.Dispose();
            if (awake) { await Refresh(); return; }
        }
        await FollowClock();
    }

    /// Puts each screen on its day or night level. A screen that is asleep or unplugged gets its turn on a later call.
    public async Task FollowClock()
    {
        if (following) { followAgain = true; return; }
        following = true;
        try
        {
            do
            {
                followAgain = false;
                foreach (var s in All.ToList())
                {
                    string name = s.Display.SaveName;
                    bool night = settings.IsNight(TimeOnly.FromDateTime(DateTime.Now));
                    if (settings.AtNight.Contains(name) == night || settings.MayWakeUp(s.Display) || !await s.Reread() || !All.Contains(s)) continue;
                    settings.Remember(s.Display, s.Level);
                    if (night) settings.AtNight.Add(name); else settings.AtNight.Remove(name);
                    s.Level = settings.LevelOf(s.Display) ?? s.Level;
                    Changed();
                }
            } while (followAgain);
        }
        finally { following = false; }
    }

    /// Changes the screen the mouse is on, and returns it. Mirrored screens change together.
    public Screen? StepUnderMouse(int step)
    {
        Native.GetCursorPos(out var mouse);
        string device = Native.Info(Native.MonitorFromPoint(mouse, 2)).Device;
        var here = All.Where(s => s.Device == device).ToList();
        foreach (var s in here) s.Level += step;
        return here.FirstOrDefault();
    }

    void Changed() { saveSoon.Stop(); saveSoon.Start(); }

    public void Reread() { foreach (var s in All) _ = s.Reread(); }

    public void Save()
    {
        saveSoon.Stop();
        foreach (var s in All) settings.Remember(s.Display, s.Level);
        settings.Save();
    }
}

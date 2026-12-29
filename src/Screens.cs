using System.Collections.ObjectModel;
using System.ComponentModel;
namespace Dimmer;

/// One screen's dimmer. Setting Level changes the real screen.
public sealed class Screen : INotifyPropertyChanged, IDisposable
{
    readonly Display display;
    readonly Overlay? overlay;
    readonly LatestWins? writer;
    readonly Action changed;
    int level;

    public Screen(Display display, int startLevel, Action changed)
    {
        (this.display, this.changed, level) = (display, changed, startLevel);
        if (display.Backend is { } backend) writer = new(backend.Write);
        else { overlay = new(display.Bounds); overlay.SetLevel(level); }
    }

    public string Id => display.Id;
    public string Name => display.Name;
    public string Device => display.Device;
    public string Method => display.Backend?.Method ?? "Software";
    public bool IsSoftware => display.Backend == null;
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Level
    {
        get => level;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (value == level) return;
            Show(value);
            writer?.Post(value);
            overlay?.SetLevel(value);
            changed();
        }
    }

    void Show(int value) { level = value; PropertyChanged?.Invoke(this, new(nameof(Level))); }

    /// Picks up changes made elsewhere, such as with the monitor's own buttons.
    public async Task Reread()
    {
        if (display.Backend is not { } backend || writer!.Busy) return;
        int before = level;
        int? now = await Task.Run(backend.Read);
        if (now is { } n && n != level && level == before && !writer.Busy) Show(n);
    }

    public void BringBackOnTop() => overlay?.BringBackOnTop();
    public void Dispose() { overlay?.Dispose(); display.Backend?.Dispose(); }
}

/// All connected screens. Remembers software levels, because those are lost when the app closes.
public sealed class ScreenList
{
    readonly Settings settings;
    readonly System.Windows.Threading.DispatcherTimer saveSoon = new() { Interval = TimeSpan.FromSeconds(1) };
    bool finding, findAgain;

    public ObservableCollection<Screen> All { get; } = [];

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
                var found = await Task.Run(Displays.Find);
                var old = All.ToList();
                All.Clear();
                foreach (var d in found) All.Add(new(d, d.Backend == null ? settings.Levels.GetValueOrDefault(d.Id, 100) : d.Level, Changed));
                foreach (var s in old) s.Dispose(); // after the new overlays are up, so a dimmed screen doesn't flash bright
            } while (findAgain);
        }
        finally { finding = false; }
    }

    /// Changes the screen the mouse is on. Mirrored screens change together.
    public void StepUnderMouse(int step)
    {
        Native.GetCursorPos(out var mouse);
        string device = Native.Info(Native.MonitorFromPoint(mouse, 2)).Device;
        foreach (var s in All) if (s.Device == device) s.Level += step;
    }

    void Changed() { saveSoon.Stop(); saveSoon.Start(); }

    public void Reread() { foreach (var s in All.ToList()) _ = s.Reread(); }

    public void Save()
    {
        saveSoon.Stop();
        foreach (var s in All) if (s.IsSoftware) settings.Levels[s.Id] = s.Level;
        settings.Save();
    }
}

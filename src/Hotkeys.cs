using System.ComponentModel;
using System.Windows.Interop;
namespace Dimmer;

/// The brighter and darker shortcuts, working in every app. Holding a key keeps going.
public sealed class Hotkeys : INotifyPropertyChanged, IDisposable
{
    readonly HwndSource window = new(new HwndSourceParameters("Dimmer hotkeys") { ParentWindow = -3 }); // a message-only window
    readonly Settings settings;
    bool paused;
    string taken = ""; // the shortcuts Windows refused

    public Hotkeys(Settings settings, Action<int> step)
    {
        this.settings = settings;
        window.AddHook((IntPtr _, int msg, IntPtr id, IntPtr _, ref bool handled) =>
        {
            if (msg == 0x312) { step(id == 1 ? 5 : -5); handled = true; }
            return 0;
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Problem => taken == "" ? "" : $"Another app already uses {taken}. Pick other keys.";

    /// For the popup, which has no room for the keys themselves.
    public string Note => !settings.Shortcuts ? "Shortcut keys are off." : taken != "" ? Problem :
        $"{Shortcut.Pair(settings.Brighter, settings.Darker)}\ndims the screen your mouse is on.";

    public Shortcut Get(bool brighter) => brighter ? settings.Brighter : settings.Darker;

    /// Giving one shortcut the other's keys swaps them.
    public void Set(bool brighter, Shortcut keys)
    {
        var (mine, other) = (Get(brighter), Get(!brighter));
        if (keys == other) other = mine;
        (settings.Brighter, settings.Darker) = brighter ? (keys, other) : (other, keys);
        Apply();
    }

    /// Lets go of the keys while new ones are being picked. Otherwise pressing the old ones would change the brightness.
    public bool Paused { set { paused = value; Apply(); } }

    /// Call after changing the settings.
    public void Apply()
    {
        Unregister();
        var refused = new List<string>();
        if (settings.Shortcuts && !paused)
            foreach (var (id, keys) in new[] { (1, settings.Brighter), (2, settings.Darker) })
                if (!Native.RegisterHotKey(window.Handle, id, keys.Modifiers, keys.Key)) refused.Add(keys.ToString());
        taken = string.Join(" and ", refused);
        PropertyChanged?.Invoke(this, new(null)); // everything may have changed
    }

    void Unregister() { Native.UnregisterHotKey(window.Handle, 1); Native.UnregisterHotKey(window.Handle, 2); }
    public void Dispose() { Unregister(); window.Dispose(); }
}

using System.ComponentModel;
using System.Windows.Interop;
namespace Dimmer;

/// Ctrl+Alt+Page Up and Page Down, working in every app. Holding a key keeps going.
public sealed class Hotkeys : INotifyPropertyChanged, IDisposable
{
    const uint CtrlAlt = 3, PageUp = 0x21, PageDown = 0x22;
    readonly HwndSource window = new(new HwndSourceParameters("Dimmer hotkeys") { ParentWindow = -3 }); // a message-only window
    bool on, taken;

    public Hotkeys(Action<int> step) => window.AddHook((IntPtr _, int msg, IntPtr id, IntPtr _, ref bool handled) =>
    {
        if (msg == 0x312) { step(id == 1 ? 5 : -5); handled = true; }
        return 0;
    });

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Note => !on ? "Shortcut keys are off." :
        taken ? "Another app already uses Ctrl+Alt+Page Up / Page Down, so the shortcut keys don't work." :
        "Ctrl+Alt+Page Up / Page Down\ndims the screen your mouse is on.";

    public bool On
    {
        get => on;
        set
        {
            Unregister();
            on = value;
            taken = on && !(Native.RegisterHotKey(window.Handle, 1, CtrlAlt, PageUp) & Native.RegisterHotKey(window.Handle, 2, CtrlAlt, PageDown));
            PropertyChanged?.Invoke(this, new(nameof(Note)));
        }
    }

    void Unregister() { Native.UnregisterHotKey(window.Handle, 1); Native.UnregisterHotKey(window.Handle, 2); }
    public void Dispose() { Unregister(); window.Dispose(); }
}

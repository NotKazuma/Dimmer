using System.Windows;
using System.Windows.Input;
namespace Dimmer;

public partial class Popup : Window
{
    readonly ScreenList screens;
    DateTime closedAt;

    public Popup(ScreenList screens, Hotkeys hotkeys)
    {
        InitializeComponent();
        this.screens = screens;
        Columns.ItemsSource = screens.Sliders;
        DataContext = hotkeys;
        SizeChanged += (_, _) => { if (IsVisible) KeepOnScreen(); };
        Deactivated += (_, _) => Close(this);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(this); };
        Closing += (_, e) => { if (!Dispatcher.HasShutdownStarted) { e.Cancel = true; Close(this); } }; // Alt+F4 only hides it
    }

    static void Close(Popup p) { if (p.IsVisible) { p.closedAt = DateTime.UtcNow; p.Hide(); } }

    /// Clicking the tray icon while open closes the popup first (it loses focus), so that click must not open it again.
    public void Toggle()
    {
        if (IsVisible) Close(this);
        else if (DateTime.UtcNow - closedAt > TimeSpan.FromMilliseconds(300)) Open();
    }

    public void Open()
    {
        Native.GetCursorPos(out var mouse);
        Show();
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        Left = mouse.X / dpi.DpiScaleX - ActualWidth / 2;
        Top = mouse.Y / dpi.DpiScaleY - ActualHeight;
        KeepOnScreen();
        Activate();
        screens.Reread();
    }

    /// On the main screen, beside the taskbar wherever that is.
    void KeepOnScreen()
    {
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left, Math.Min(Left, area.Right - ActualWidth));
        Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - ActualHeight));
    }
}

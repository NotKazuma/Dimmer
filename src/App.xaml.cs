using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
namespace Dimmer;

public partial class App : Application
{
    readonly Settings settings = Settings.Load();
    readonly List<EventWaitHandle> signals = []; // kept here so they aren't garbage collected
    Mutex? onlyOne;
    ScreenList? screens;
    Hotkeys? hotkeys;
    Forms.NotifyIcon? tray;
    MainWindow? main;
    bool toldAboutTray;
    Native.WinEventProc? foregroundChanged; // kept here so it isn't garbage collected while Windows still calls it
    IntPtr foregroundHook;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool Has(string arg) => e.Args.Contains(arg);

        if (Has("--uninstall")) { Installer.Uninstall(Has("--quiet")); Shutdown(); return; }
        if (Path.GetFileName(Environment.ProcessPath!).Contains("Setup", StringComparison.OrdinalIgnoreCase))
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose;
            new SetupWindow().Show();
            return;
        }

        onlyOne = new(true, Paths.Signal("Running"), out bool first);
        if (!first)
        {   // Already running, probably in the tray: bring that one up instead.
            if (EventWaitHandle.TryOpenExisting(Paths.Signal("Open"), out var other)) using (other) other.Set();
            Shutdown();
            return;
        }

        screens = new(settings);
        var meter = new Meter();
        hotkeys = new(settings, step => { if (screens.StepUnderMouse(step) is { } s) meter.ShowFor(s); });
        hotkeys.Apply();
        main = new(screens, settings, hotkeys, WindowClosed);
        var popup = new Popup(screens, hotkeys);
        Listen("Open", main.BringUp);
        Listen("Quit", Shutdown);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Dimmer", null, (_, _) => main.BringUp());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());
        tray = new() { Text = "Dimmer", ContextMenuStrip = menu };
        using (var icon = GetResourceStream(new Uri("app.ico", UriKind.Relative)).Stream) tray.Icon = new(icon, Forms.SystemInformation.SmallIconSize);
        tray.MouseClick += (_, m) => { if (m.Button == Forms.MouseButtons.Left) popup.Toggle(); };
        tray.Visible = true;

        foregroundChanged = (_, _, _, _, _, _, _) => { foreach (var s in screens.All) s.BringBackOnTop(); };
        foregroundHook = Native.SetWinEventHook(3, 3, 0, foregroundChanged, 0, 0, 0);

        // Windows sends several of these for one change, so wait until it settles.
        var settle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        settle.Tick += async (_, _) => { settle.Stop(); await screens.Refresh(); };
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => { settle.Stop(); settle.Start(); });

        // Looking at the clock now and then also covers waking from sleep, and a screen that was off when night began.
        var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        clock.Tick += (_, _) => _ = screens.Tick();
        clock.Start();

        await screens.Refresh();
        if (!Has("--tray")) main.BringUp();
    }

    void Listen(string name, Action act)
    {
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Paths.Signal(name));
        signals.Add(signal);
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => Dispatcher.BeginInvoke(act), null, Timeout.Infinite, false);
    }

    void WindowClosed()
    {
        if (!settings.StayInTray) { Shutdown(); return; }
        if (toldAboutTray) return;
        toldAboutTray = true;
        tray!.ShowBalloonTip(5000, "Dimmer is still running", "Click this icon for the sliders. Right-click it to exit.", Forms.ToolTipIcon.None);
    }

    /// Scrolling anywhere on a column moves its slider. Used by the Column template.
    void Column_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ISlider s) s.Level += Math.Sign(e.Delta) * 5;
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (tray != null)
        {
            screens!.Save();
            tray.Dispose();
            hotkeys!.Dispose();
            Native.UnhookWinEvent(foregroundHook);
            foreach (var s in screens.All) s.Dispose();
        }
        base.OnExit(e);
    }
}

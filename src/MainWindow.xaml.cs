using System.Windows;
namespace Dimmer;

public partial class MainWindow : Window
{
    readonly ScreenList screens;
    readonly Settings settings;
    readonly Hotkeys hotkeys;

    public MainWindow(ScreenList screens, Settings settings, Hotkeys hotkeys, Action closed)
    {
        InitializeComponent();
        (this.screens, this.settings, this.hotkeys) = (screens, settings, hotkeys);
        Columns.ItemsSource = screens.All;
        DataContext = hotkeys;
        Stay.IsChecked = settings.StayInTray;
        Shortcuts.IsChecked = settings.Shortcuts;
        Version.Text = "Version " + typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        // Pick up changes made while another window was in front, such as with a monitor's own buttons.
        Activated += (_, _) => { screens.Reread(); Startup.IsChecked = Paths.StartsWithWindows; };
        Closing += (_, e) => { e.Cancel = true; Hide(); closed(); }; // quitting the app ignores this Cancel
    }

    public void BringUp()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    // Checked and Unchecked instead of Click, because screen readers flip a switch without clicking it.
    // They also fire when the code above fills in a switch, so each one ignores a value that is already saved.
    void Startup_Changed(object sender, RoutedEventArgs e)
    {
        bool on = Startup.IsChecked == true;
        if (on != Paths.StartsWithWindows) Paths.SetStartWithWindows(on, Environment.ProcessPath!);
    }

    void Stay_Changed(object sender, RoutedEventArgs e)
    {
        bool on = Stay.IsChecked == true;
        if (on != settings.StayInTray) { settings.StayInTray = on; settings.Save(); }
    }

    void Shortcuts_Changed(object sender, RoutedEventArgs e)
    {
        bool on = Shortcuts.IsChecked == true;
        if (on != settings.Shortcuts) { hotkeys.On = settings.Shortcuts = on; settings.Save(); }
    }
}

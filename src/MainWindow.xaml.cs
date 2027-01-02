using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
namespace Dimmer;

public partial class MainWindow : Window
{
    readonly ScreenList screens;
    readonly Settings settings;
    readonly Hotkeys hotkeys;
    Button? picking; // the shortcut button that is waiting for new keys

    public MainWindow(ScreenList screens, Settings settings, Hotkeys hotkeys, Action closed)
    {
        InitializeComponent();
        (this.screens, this.settings, this.hotkeys) = (screens, settings, hotkeys);
        Columns.ItemsSource = screens.Sliders;
        Stay.IsChecked = settings.StayInTray;
        Shortcuts.IsChecked = settings.Shortcuts;
        Night.IsChecked = settings.Night;
        SetUpTime(NightFrom, () => settings.NightFrom, t => settings.NightFrom = t);
        SetUpTime(NightTo, () => settings.NightTo, t => settings.NightTo = t);
        Version.Text = "Version " + typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        hotkeys.PropertyChanged += (_, _) => ShowKeys();
        ShowKeys();
        // Pick up changes made while another window was in front, such as with a monitor's own buttons.
        Activated += (_, _) => { screens.Reread(); Startup.IsChecked = Paths.StartsWithWindows; };
        Deactivated += (_, _) => StopPicking();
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
        if (on != settings.Shortcuts) { settings.Shortcuts = on; hotkeys.Apply(); settings.Save(); }
    }

    void Night_Changed(object sender, RoutedEventArgs e)
    {
        bool on = Night.IsChecked == true;
        if (on != settings.Night) { settings.Night = on; NightChanged(); }
    }

    void NightChanged() { settings.Save(); _ = screens.FollowClock(); }

    /// Takes a typed time in any form Windows understands. The arrow keys and the mouse wheel move it by 15 minutes.
    void SetUpTime(TextBox box, Func<TimeOnly> get, Action<TimeOnly> set)
    {
        void Fill() => box.Text = get().ToString("t");
        void Use(TimeOnly time) { if (time != get()) { set(time); NightChanged(); } Fill(); }
        void UseTyped() => Use(TimeOnly.TryParse(box.Text, out var typed) ? typed : get());
        void Step(int direction) { UseTyped(); Use(get().AddMinutes(15 * direction)); }
        Fill();
        box.LostKeyboardFocus += (_, _) => UseTyped();
        box.GotKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(box.SelectAll); // after the click that gave it focus
        box.PreviewMouseWheel += (_, e) => { Step(Math.Sign(e.Delta)); e.Handled = true; };
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) UseTyped(); else if (e.Key == Key.Up) Step(1); else if (e.Key == Key.Down) Step(-1); else return;
            box.SelectAll();
            e.Handled = true;
        };
    }

    void ShowKeys()
    {
        foreach (var button in new[] { Brighter, Darker })
        {
            var keys = hotkeys.Get(button == Brighter);
            button.Content = button == picking ? "Press new keys" : keys.ToString();
            AutomationProperties.SetName(button, $"{button.Name}: {button.Content}");
        }
        KeyProblem.Text = hotkeys.Problem;
        KeyProblem.Visibility = hotkeys.Problem == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    void Key_Click(object sender, RoutedEventArgs e)
    {
        if (picking == sender) { StopPicking(); return; }
        picking = (Button)sender;
        picking.Focus();
        hotkeys.Paused = true;
    }

    void Key_LostFocus(object sender, KeyboardFocusChangedEventArgs e) { if (picking == sender) StopPicking(); }

    void StopPicking()
    {
        if (picking == null) return;
        picking = null;
        hotkeys.Paused = false;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (picking == null) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, var k => k };
        uint held = (uint)Keyboard.Modifiers; // the same values as Shortcut's
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        if (key == Key.Escape && held == 0) { StopPicking(); return; }
        if (!Shortcut.Allowed(held)) { picking.Content = "Hold Ctrl or Alt too"; return; }
        hotkeys.Set(picking == Brighter, new(held, (uint)KeyInterop.VirtualKeyFromKey(key)));
        StopPicking();
        settings.Save();
    }
}

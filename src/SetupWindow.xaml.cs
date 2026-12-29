using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
namespace Dimmer;

public partial class SetupWindow : Window
{
    bool done;

    public SetupWindow()
    {
        InitializeComponent();
        Logo.Source = BitmapDecoder.Create(new Uri("pack://application:,,,/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(f => f.PixelWidth);
        Version.Text = "Version " + typeof(SetupWindow).Assembly.GetName().Version!.ToString(3);
        if (File.Exists(Paths.InstalledExe))
        {   // Updating: keep the choices already made.
            Go.Content = "Update"; Startup.IsChecked = Paths.StartsWithWindows; Desktop.IsChecked = File.Exists(Paths.DesktopLink);
        }
        if (Installer.InsideAnotherApp())
        {
            Message.Text = "Setup was opened from inside another app, so Windows would hide the installed files. Open this file from File Explorer instead.";
            Options.Visibility = Go.Visibility = Visibility.Collapsed;
        }
    }

    async void Go_Click(object sender, RoutedEventArgs e)
    {
        if (done) { Process.Start(new ProcessStartInfo(Paths.InstalledExe) { UseShellExecute = false })?.Dispose(); Close(); return; }
        Go.IsEnabled = false; Message.Text = "Installing...";
        try
        {
            if (!await Task.Run(Installer.CloseRunningApp)) Message.Text = "Dimmer is still open. Exit it from the tray, then click the button again.";
            else
            {
                Installer.Install(Desktop.IsChecked == true, Startup.IsChecked == true);
                done = true; Go.Content = "Open Dimmer"; Options.Visibility = Visibility.Collapsed;
                Message.Text = "Installed. You can find it in the Start menu, and remove it from Windows Settings > Apps.";
            }
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or COMException) { Message.Text = "Couldn't install: " + x.Message; }
        Go.IsEnabled = true;
    }
}

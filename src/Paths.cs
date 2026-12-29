using Microsoft.Win32;
namespace Dimmer;

/// Every place the installed app touches. Setting DIMMER_TEST to a folder redirects all of it there,
/// so installing and uninstalling can be tested without affecting the real app.
public static class Paths
{
    public static readonly string? TestRoot = Environment.GetEnvironmentVariable("DIMMER_TEST");
    static readonly string Suffix = TestRoot == null ? "" : ".Test";
    static string Folder(Environment.SpecialFolder f) => TestRoot == null ? Environment.GetFolderPath(f) : Path.Combine(TestRoot, f.ToString());

    public static string InstallDir => Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), "Programs", "Dimmer");
    public static string InstalledExe => Path.Combine(InstallDir, "Dimmer.exe");
    public static string SettingsDir => Path.Combine(Folder(Environment.SpecialFolder.ApplicationData), "Dimmer");
    public static string SettingsFile => Path.Combine(SettingsDir, "settings.json");
    public static string StartMenuLink => Path.Combine(Folder(Environment.SpecialFolder.Programs), "Dimmer.lnk");
    public static string DesktopLink => Path.Combine(Folder(Environment.SpecialFolder.DesktopDirectory), "Dimmer.lnk");
    public static string UninstallKey => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Dimmer" + Suffix;
    public static string Signal(string name) => "Dimmer." + name + Suffix;

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string RunName => "Dimmer" + Suffix;
    public static bool StartsWithWindows
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(RunName) != null; }
    }
    public static void SetStartWithWindows(bool on, string exe)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(RunName, $"\"{exe}\" --tray"); else k.DeleteValue(RunName, false);
    }
}

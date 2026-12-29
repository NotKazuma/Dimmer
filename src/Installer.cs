using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
namespace Dimmer;

/// Installs for the current user only, so it never needs admin rights. The setup is this same exe under another name.
public static class Installer
{
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int length, char[]? name);

    /// True when started by a Store-style app. Windows then hides anything written to AppData from the rest of the PC.
    public static bool InsideAnotherApp()
    {
        int n = 0;
        return Paths.TestRoot == null && GetCurrentPackageFullName(ref n, null) != 15700; // 15700 = not in a package
    }

    /// Asks a running copy to save and close. False if it is still open after 5 seconds.
    public static bool CloseRunningApp()
    {
        if (EventWaitHandle.TryOpenExisting(Paths.Signal("Quit"), out var quit)) using (quit) quit.Set();
        for (int i = 0; i < 50; i++)
        {
            if (!Mutex.TryOpenExisting(Paths.Signal("Running"), out var m)) return true;
            m.Dispose(); Thread.Sleep(100);
        }
        return false;
    }

    public static void Install(bool desktop, bool startup)
    {
        Directory.CreateDirectory(Paths.InstallDir);
        CopyWhenFree(Environment.ProcessPath!, Paths.InstalledExe);
        Link(Paths.StartMenuLink);
        if (desktop) Link(Paths.DesktopLink); else if (File.Exists(Paths.DesktopLink)) File.Delete(Paths.DesktopLink);
        Paths.SetStartWithWindows(startup, Paths.InstalledExe);

        using var k = Registry.CurrentUser.CreateSubKey(Paths.UninstallKey);
        k.SetValue("DisplayName", "Dimmer");
        k.SetValue("DisplayVersion", typeof(Installer).Assembly.GetName().Version!.ToString(3));
        k.SetValue("Publisher", "NotKazuma");
        k.SetValue("DisplayIcon", Paths.InstalledExe);
        k.SetValue("InstallLocation", Paths.InstallDir);
        k.SetValue("UninstallString", $"\"{Paths.InstalledExe}\" --uninstall");
        k.SetValue("QuietUninstallString", $"\"{Paths.InstalledExe}\" --uninstall --quiet");
        k.SetValue("EstimatedSize", (int)(new FileInfo(Paths.InstalledExe).Length / 1024), RegistryValueKind.DWord);
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    /// A program that just closed can stay locked for a moment.
    static void CopyWhenFree(string from, string to)
    {
        for (int i = 0; ; i++)
            try { File.Copy(from, to, true); return; }
            catch (IOException) when (i < 20) { Thread.Sleep(150); }
    }

    static void Link(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = Paths.InstalledExe;
        link.WorkingDirectory = Paths.InstallDir;
        link.Description = "A brightness slider for every screen";
        link.Save();
    }

    public static void Uninstall(bool quiet)
    {
        if (!quiet && MessageBox.Show("Uninstall Dimmer?\n\nScreens dimmed by software go back to full brightness.", "Dimmer", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!CloseRunningApp()) { if (!quiet) MessageBox.Show("Dimmer is still open. Exit it from the tray, then uninstall again.", "Dimmer"); return; }
        foreach (var file in new[] { Paths.StartMenuLink, Paths.DesktopLink, Paths.SettingsFile }) if (File.Exists(file)) File.Delete(file);
        if (Directory.Exists(Paths.SettingsDir) && !Directory.EnumerateFileSystemEntries(Paths.SettingsDir).Any()) Directory.Delete(Paths.SettingsDir);
        Paths.SetStartWithWindows(false, "");
        Registry.CurrentUser.DeleteSubKeyTree(Paths.UninstallKey, false);
        // A running program can't delete itself, so a hidden command does it a moment later. It removes only this
        // file, and the folder only if nothing else is in it.
        Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c ping -n 3 127.0.0.1 >nul & del /q \"{Paths.InstalledExe}\" & rmdir \"{Paths.InstallDir}\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })?.Dispose();
        if (!quiet) MessageBox.Show("Dimmer was uninstalled.", "Dimmer");
    }
}

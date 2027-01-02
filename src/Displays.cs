using System.Runtime.InteropServices;
namespace Dimmer;

/// A connected screen. Backend is null when it takes no brightness commands and needs the overlay.
/// Level is what the backlight reports, 0 to 100.
public record Display(string Path, string Name, string Device, Native.Rect Bounds, IBackend? Backend, int Level)
{
    /// What the monitor calls its model, such as IPS1850.
    public string Model => Path.Split('#') is [_, var model, ..] ? model : Path;
    /// Names the screen in the settings. Path won't do: it includes the port, so it changes when a USB adapter is moved.
    /// The two kinds are kept apart, so a backlight's level is never used as extra darkness when its monitor is slow to answer.
    public string SaveName => Backend == null ? SoftwareName : BacklightName;
    public string SoftwareName => $"{Model} {Name}";
    public string BacklightName => $"{Model} {Name} backlight";
}

public static class Displays
{
    /// Slow (talks to every monitor), so call it off the UI thread.
    public static List<Display> Find()
    {
        var monitors = new Dictionary<string, (IntPtr Handle, Native.Rect Bounds)>();
        Native.EnumDisplayMonitors(0, 0, (h, _, _, _) => { var i = Native.Info(h); monitors[i.Device] = (h, i.Bounds); return true; }, 0);

        var found = new List<Display>();
        // Mirrored screens share one device, so group them to hand out that device's DDC/CI monitors.
        foreach (var group in ActiveTargets().GroupBy(t => t.Device))
        {
            if (!monitors.TryGetValue(group.Key, out var monitor)) continue;
            var ddc = new Queue<(DdcBackend Backend, int Level)>(DdcMonitors(monitor.Handle));
            foreach (var t in group)
            {
                IBackend? backend = new LaptopBackend(InstanceName(t.Path));
                int? level = IsInternal(t.Output) ? backend.Read() : null;
                if (level == null)
                {
                    backend = null;
                    if (!IsInternal(t.Output) && ddc.TryDequeue(out var d)) (backend, level) = (d.Backend, d.Level);
                }
                found.Add(new(t.Path, ConnectionName(t.Output, Adapter(t.Device)), t.Device, monitor.Bounds, backend, level ?? 100));
            }
            foreach (var (unused, _) in ddc) unused.Dispose();
        }
        return Number(found);
    }

    static IEnumerable<(string Device, string Path, uint Output)> ActiveTargets()
    {
        if (Native.GetDisplayConfigBufferSizes(Native.ActivePaths, out uint pathCount, out uint modeCount) != 0) yield break;
        var paths = new Native.DisplayPath[pathCount];
        var modes = new Native.DisplayMode[modeCount];
        if (Native.QueryDisplayConfig(Native.ActivePaths, ref pathCount, paths, ref modeCount, modes, 0) != 0) yield break;
        foreach (var p in paths.Take((int)pathCount))
        {
            var source = new Native.SourceName { Header = new() { Type = 1, Size = (uint)Marshal.SizeOf<Native.SourceName>(), Adapter = p.SourceAdapter, Id = p.SourceId } };
            var target = new Native.TargetName { Header = new() { Type = 2, Size = (uint)Marshal.SizeOf<Native.TargetName>(), Adapter = p.TargetAdapter, Id = p.TargetId } };
            if (Native.DisplayConfigGetDeviceInfo(ref source) == 0 && Native.DisplayConfigGetDeviceInfo(ref target) == 0)
                yield return (source.Device, target.Path, target.OutputTechnology);
        }
    }

    static List<(DdcBackend, int)> DdcMonitors(IntPtr monitor)
    {
        var working = new List<(DdcBackend, int)>();
        if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) return working;
        var physical = new Native.PhysicalMonitor[count];
        if (!Native.GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) return working;
        foreach (var p in physical)
        {
            var backend = new DdcBackend(p.Handle);
            if (backend.Read() is { } level) working.Add((backend, level)); else backend.Dispose();
        }
        return working;
    }

    static string Adapter(string device)
    {
        for (uint i = 0; ; i++)
        {
            var d = new Native.DisplayDevice { Size = Marshal.SizeOf<Native.DisplayDevice>() };
            if (!Native.EnumDisplayDevices(null, i, ref d, 0)) return "";
            if (d.Name == device) return d.Description;
        }
    }

    static bool IsInternal(uint output) => output is 6 or 11 or 13 or 0x80000000; // LVDS, embedded DisplayPort, embedded UDI, internal

    /// Screens are named by how they're plugged in: cheap monitors often report useless names such as "HDMI" on a VGA cable.
    public static string ConnectionName(uint output, string adapter) =>
        IsInternal(output) ? "Laptop" :
        adapter.Contains("USB", StringComparison.OrdinalIgnoreCase) ? "USB" :
        output switch { 0 => "VGA", 4 => "DVI", 5 => "HDMI", 10 => "DisplayPort", 15 => "Wireless", _ => "Screen" };

    /// \\?\DISPLAY#AUO61ED#5&255&UID4354#{guid} is called DISPLAY\AUO61ED\5&255&UID4354_0 in WMI. This leaves off the "0".
    public static string InstanceName(string path)
    {
        var parts = path.Replace(@"\\?\", "").Split('#');
        return string.Join('\\', parts.Take(3)) + "_";
    }

    /// Two HDMI screens become "HDMI 1" and "HDMI 2".
    static List<Display> Number(List<Display> all) => [.. all.Select(d =>
    {
        var same = all.Where(o => o.Name == d.Name).ToList();
        return same.Count == 1 ? d : d with { Name = $"{d.Name} {same.IndexOf(d) + 1}" };
    })];
}

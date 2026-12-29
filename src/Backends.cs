using System.Management;
namespace Dimmer;

/// One way of changing a screen's brightness. Levels are always 0 to 100.
public interface IBackend : IDisposable
{
    string Method { get; }
    /// The level the screen reports, or null if it has none to report.
    int? Read();
    void Write(int level);
}

/// Laptop panels: Windows controls the backlight.
public sealed class LaptopBackend(string instance) : IBackend
{
    public string Method => "Backlight";

    ManagementObject? Find(string cls)
    {
        using var search = new ManagementObjectSearcher(@"root\wmi", $"SELECT * FROM {cls}");
        foreach (ManagementObject o in search.Get())
        {
            if (((string)o["InstanceName"]).StartsWith(instance, StringComparison.OrdinalIgnoreCase)) return o;
            o.Dispose();
        }
        return null;
    }

    public int? Read()
    {
        try { using var o = Find("WmiMonitorBrightness"); return o == null ? null : (byte)o["CurrentBrightness"]; }
        catch (ManagementException) { return null; } // no screen on this PC has a backlight Windows can control
    }

    public void Write(int level)
    {
        using var o = Find("WmiMonitorBrightnessMethods");
        o?.InvokeMethod("WmiSetBrightness", [0u, (byte)level]);
    }

    public void Dispose() { }
}

/// Monitors that take brightness commands over the video cable (DDC/CI).
public sealed class DdcBackend(IntPtr handle) : IBackend
{
    readonly Lock gate = new();
    bool closed;
    uint min, max;
    public string Method => "Backlight";

    // Monitors often miss a command, so each one gets three tries.
    static bool Retry(Func<bool> command)
    {
        for (int i = 0; i < 3; i++) { if (command()) return true; Thread.Sleep(40); }
        return false;
    }

    public int? Read()
    {
        lock (gate)
        {
            uint current = 0;
            if (closed || !Retry(() => Native.GetMonitorBrightness(handle, out min, out current, out max)) || max <= min) return null;
            return (int)Math.Round((current - min) * 100.0 / (max - min));
        }
    }

    public void Write(int level)
    {
        lock (gate)
            if (!closed) Retry(() => Native.SetMonitorBrightness(handle, min + (uint)Math.Round(level * (max - min) / 100.0)));
    }

    public void Dispose()
    {
        lock (gate) { if (!closed) Native.DestroyPhysicalMonitor(handle); closed = true; }
    }
}

/// Runs a slow write in the background. If values arrive faster than it can keep up, only the newest is written.
public sealed class LatestWins(Action<int> write)
{
    readonly Lock gate = new();
    int? next;
    bool running;

    public bool Busy { get { lock (gate) return running; } }

    public void Post(int value)
    {
        lock (gate) { next = value; if (running) return; running = true; }
        Task.Run(() =>
        {
            while (true)
            {
                int v;
                lock (gate) { if (next is not { } n) { running = false; return; } v = n; next = null; }
                try { write(v); } catch (Exception e) { System.Diagnostics.Trace.WriteLine(e); } // e.g. unplugged mid-write
            }
        });
    }
}

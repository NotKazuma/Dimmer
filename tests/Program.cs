using Dimmer;

// "screens" lists what's connected. "hardware" also nudges each backlight and puts it back.
if (args is ["screens"] or ["hardware"])
{
    foreach (var d in Displays.Find())
    {
        Console.WriteLine($"{d.Name,-10} {d.Device} {d.Bounds.Right - d.Bounds.Left}x{d.Bounds.Bottom - d.Bounds.Top}  {d.Backend?.GetType().Name ?? "overlay"}  level {d.Level}");
        if (args[0] == "hardware" && d.Backend is { } b)
        {
            int other = d.Level >= 50 ? d.Level - 20 : d.Level + 20;
            try { b.Write(other); Thread.Sleep(400); Console.WriteLine($"  wrote {other}, screen reports {b.Read()}"); }
            finally { b.Write(d.Level); Thread.Sleep(400); Console.WriteLine($"  put back {d.Level}, screen reports {b.Read()}"); }
        }
        d.Backend?.Dispose();
    }
    return 0;
}

int failed = 0;
void Check(string what, bool ok) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (!ok) failed++; }

Check("curve: level 100 leaves the screen untouched", Curve.Opacity(100) == 0);
Check("curve: every step down is darker", Enumerable.Range(0, 100).All(l => Curve.Opacity(l) > Curve.Opacity(l + 1)));
Check("curve: stays between clear and black", Enumerable.Range(0, 101).All(l => Curve.Opacity(l) is >= 0 and <= 1));
Check("the screen never goes fully black", Curve.SafeOpacity(0) <= Curve.MaxOpacity);

Check("a display path maps to its WMI name", Displays.InstanceName(@"\\?\DISPLAY#AUO61ED#5&255cae9b&0&UID4354#{e6f07b5f}") == @"DISPLAY\AUO61ED\5&255cae9b&0&UID4354_");
Check("a USB adapter is named USB even when it reports HDMI", Displays.ConnectionName(5, "MacroSilicon USB Display") == "USB");

var written = new List<int>();
var writer = new LatestWins(v => { Thread.Sleep(20); lock (written) written.Add(v); });
for (int i = 0; i <= 100; i++) writer.Post(i);
while (writer.Busy) Thread.Sleep(5);
Check($"a fast drag ends on the last value, in few writes ({written.Count})", written[^1] == 100 && written.Count < 10);

Console.WriteLine(failed == 0 ? "All passed" : $"{failed} failed");
return failed;

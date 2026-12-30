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

Display Usb(string port, string name = "USB") => new($@"\\?\DISPLAY#IPS1850#{port}&0&UID256#{{e6f07b5f}}", name, @"\\.\DISPLAY5", default, null, 100);
var settings = new Settings();
Check("a new screen starts at full brightness", settings.LevelOf(Usb("9&2f4f56fe")) == 100);
settings.Levels[Usb("9&2f4f56fe").Path] = 76;
Check("a level saved by 1.0.0 is found again on another USB port", settings.LevelOf(Usb("9&8cd360a")) == 76);
settings.Levels[Usb("9&8cd360a").Path] = 100;
Check("a 100 that 1.0.0 wrote after forgetting doesn't win", settings.LevelOf(Usb("9&8cd360a")) == 76);
settings.Remember(Usb("9&8cd360a"), 40);
Check("a level survives moving the USB adapter", settings.LevelOf(Usb("9&edcd400")) == 40);
Check("the 1.0.0 entries are replaced", settings.Levels.Count == 1);
settings.Remember(Usb("9&1", "USB 1"), 30); settings.Remember(Usb("9&2", "USB 2"), 60);
Check("two monitors of one model keep their own levels", settings.LevelOf(Usb("9&1", "USB 1")) == 30 && settings.LevelOf(Usb("9&2", "USB 2")) == 60);

var written = new List<int>();
var writer = new LatestWins(v => { Thread.Sleep(20); lock (written) written.Add(v); });
for (int i = 0; i <= 100; i++) writer.Post(i);
while (writer.Busy) Thread.Sleep(5);
Check($"a fast drag ends on the last value, in few writes ({written.Count})", written[^1] == 100 && written.Count < 10);

Console.WriteLine(failed == 0 ? "All passed" : $"{failed} failed");
return failed;

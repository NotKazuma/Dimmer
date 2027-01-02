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
Check("backlight: the monitor reports back the level it was given", Enumerable.Range(Curve.BacklightFloor, 81).All(l => Curve.LevelForBacklight(Curve.Backlight(l)) == l));
Check("backlight: full at 100, lowest from the floor down", Curve.Backlight(100) == 100 && Enumerable.Range(0, Curve.BacklightFloor + 1).All(l => Curve.Backlight(l) == 0));
Check("extra dark: starts clear at the floor, every step down is darker", Curve.ExtraDark(Curve.BacklightFloor) == 0 && Enumerable.Range(0, Curve.BacklightFloor).All(l => Curve.ExtraDark(l) > Curve.ExtraDark(l + 1)));
Check("extra dark: stays readable at 0", Curve.ExtraDark(0) is > 0.6 and < 0.8);

Check("a display path maps to its WMI name", Displays.InstanceName(@"\\?\DISPLAY#AUO61ED#5&255cae9b&0&UID4354#{e6f07b5f}") == @"DISPLAY\AUO61ED\5&255cae9b&0&UID4354_");
Check("a USB adapter is named USB even when it reports HDMI", Displays.ConnectionName(5, "MacroSilicon USB Display") == "USB");

Display Usb(string port, string name = "USB") => new($@"\\?\DISPLAY#IPS1850#{port}&0&UID256#{{e6f07b5f}}", name, @"\\.\DISPLAY5", default, null, 100);
var settings = new Settings();
Check("a new screen has no saved level", settings.LevelOf(Usb("9&2f4f56fe")) == null);
settings.Levels[Usb("9&2f4f56fe").Path] = 76;
Check("a level saved by 1.0.0 is found again on another USB port", settings.LevelOf(Usb("9&8cd360a")) == 76);
settings.Levels[Usb("9&8cd360a").Path] = 100;
Check("a 100 that 1.0.0 wrote after forgetting doesn't win", settings.LevelOf(Usb("9&8cd360a")) == 76);
settings.Remember(Usb("9&8cd360a"), 40);
Check("a level survives moving the USB adapter", settings.LevelOf(Usb("9&edcd400")) == 40);
Check("the 1.0.0 entries are replaced", settings.Levels.Count == 1);
settings.Remember(Usb("9&1", "USB 1"), 30); settings.Remember(Usb("9&2", "USB 2"), 60);
Check("two monitors of one model keep their own levels", settings.LevelOf(Usb("9&1", "USB 1")) == 30 && settings.LevelOf(Usb("9&2", "USB 2")) == 60);

TimeOnly T(int h, int m = 0) => new(h, m);
var nights = new Settings { Night = true, NightFrom = T(20), NightTo = T(7) };
Check("night runs past midnight", nights.IsNight(T(20)) && nights.IsNight(T(0)) && nights.IsNight(T(6, 59)) && !nights.IsNight(T(7)) && !nights.IsNight(T(19, 59)));
(nights.NightFrom, nights.NightTo) = (T(1), T(5));
Check("night can also stay within one day", nights.IsNight(T(1)) && !nights.IsNight(T(5)) && !nights.IsNight(T(0, 59)));
nights.NightTo = T(1);
Check("the same start and end means no night", !Enumerable.Range(0, 24).Any(h => nights.IsNight(T(h))));
nights.Night = false; nights.NightTo = T(5);
Check("switched off means no night", !nights.IsNight(T(2)));

var usb = Usb("9&1");
nights.Remember(usb, 71); nights.AtNight.Add(usb.SaveName);
Check("the first night is half as bright", nights.LevelOf(usb) == 35);
nights.Remember(usb, 20);
Check("a level set at night is kept for the night", nights.LevelOf(usb) == 20);
nights.AtNight.Remove(usb.SaveName);
Check("and the day level is still there", nights.LevelOf(usb) == 71);

var asleep = Usb("9&1", "HDMI");
var awake = asleep with { Backend = new DdcBackend(0) };
var wake = new Settings();
Check("an ordinary software screen isn't waited for", !wake.MayWakeUp(asleep));
wake.Remember(awake, 20);
Check("a backlight that doesn't answer isn't dimmed by its saved level", wake.LevelOf(asleep) == null && wake.MayWakeUp(asleep) && wake.LevelOf(awake) == 20);
wake.Remember(asleep, 100);
Check("it is still waited for after saving", wake.MayWakeUp(asleep));
wake.Remember(asleep, 40);
Check("unless it gets dimmed by software", !wake.MayWakeUp(asleep) && wake.LevelOf(asleep) == 40);
wake.Remember(awake, 30);
Check("once it answers, its software level is forgotten", wake.LevelOf(asleep) == null && wake.LevelOf(awake) == 30);

nights.Brighter = new(Shortcut.Ctrl | Shortcut.Shift, 0x77);
var copy = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(nights))!;
Check("settings survive saving", copy.NightTo == T(5) && copy.Brighter == nights.Brighter && copy.NightLevels.Count == 1 && copy.Levels.Count == 1);
var from101 = System.Text.Json.JsonSerializer.Deserialize<Settings>("""{"Levels":{"IPS1850 USB":71},"StayInTray":true,"Shortcuts":true}""")!;
Check("settings from 1.0.1 still load", from101.LevelOf(usb) == 71 && !from101.Night && from101.Darker == new Shortcut(3, 0x22));

Check($"shortcuts have readable names ({Shortcut.Pair(settings.Brighter, settings.Darker)}, {nights.Brighter})", new Shortcut(3, 0x21).ToString() != new Shortcut(3, 0x69).ToString() && nights.Brighter.ToString() == "Ctrl+Shift+F8");
Check("a shortcut needs Ctrl, Alt or Win", !Shortcut.Allowed(0) && !Shortcut.Allowed(Shortcut.Shift) && Shortcut.Allowed(Shortcut.Alt));

var (a, b2) = (new FakeSlider("a", 80), new FakeSlider("b", 20));
var both = new AllScreens([a, b2]);
both.Level = 40;
Check("all: shows the brightest, the other keeps its share", a.Level == 40 && b2.Level == 10);
both.Level = 0; both.Level = 80;
Check("all: down to 0 and back loses nothing", a.Level == 80 && b2.Level == 20);
b2.Level = 100;
Check("all: follows a screen moved by itself", both.Level == 100);
both.Level = 50;
Check("all: uses the new difference after that", a.Level == 40 && b2.Level == 50);
(a.Level, b2.Level) = (0, 0); both.Level = 30;
Check("all: screens that are all at 0 rise together", a.Level == 30 && b2.Level == 30);

var written = new List<int>();
var writer = new LatestWins(v => { Thread.Sleep(20); lock (written) written.Add(v); });
for (int i = 0; i <= 100; i++) writer.Post(i);
while (writer.Busy) Thread.Sleep(5);
Check($"a fast drag ends on the last value, in few writes ({written.Count})", written[^1] == 100 && written.Count < 10);

Console.WriteLine(failed == 0 ? "All passed" : $"{failed} failed");
return failed;

class FakeSlider(string name, int level) : ISlider
{
    public string Name => name;
    public string Method => "";
    public int Level { get => level; set { if (level != value) { level = value; PropertyChanged?.Invoke(this, new(nameof(Level))); } } }
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}

using System.Text.Json;
namespace Dimmer;

public sealed class Settings
{
    /// The level of each screen by day, or all the time when Night is off.
    public Dictionary<string, int> Levels { get; set; } = [];
    public Dictionary<string, int> NightLevels { get; set; } = [];
    /// The screens that are on their night level now. Kept per screen, because one may be off or unplugged when the time comes.
    public HashSet<string> AtNight { get; set; } = [];
    public bool StayInTray { get; set; } = true;
    public bool Shortcuts { get; set; } = true;
    public Shortcut Brighter { get; set; } = new(Shortcut.Ctrl | Shortcut.Alt, 0x21); // Page Up
    public Shortcut Darker { get; set; } = new(Shortcut.Ctrl | Shortcut.Alt, 0x22); // Page Down
    public bool Night { get; set; }
    public TimeOnly NightFrom { get; set; } = new(20, 0);
    public TimeOnly NightTo { get; set; } = new(7, 0);

    /// The night can run past midnight.
    public bool IsNight(TimeOnly now) => Night && (NightFrom <= NightTo ? now >= NightFrom && now < NightTo : now >= NightFrom || now < NightTo);

    /// The saved level for the time of day the screen is on, or null for a screen that is new.
    public int? LevelOf(Display d)
    {
        // An old entry at 100 is skipped: 1.0.0 also wrote those by itself, after a USB adapter had moved.
        int? day = Levels.TryGetValue(d.SaveName, out int level) ? level :
            Levels.Where(l => IsOldName(l.Key, d) && l.Value < 100).Select(l => (int?)l.Value).LastOrDefault();
        if (!AtNight.Contains(d.SaveName)) return day;
        return NightLevels.TryGetValue(d.SaveName, out int night) ? night : (day ?? 100) / 2; // the first night
    }

    /// True for a screen that had a backlight before but doesn't answer now, for example because it is asleep.
    /// Once it has been dimmed by software it counts as a software screen, in case its commands were switched off for good.
    public bool MayWakeUp(Display d) => d.Backend == null && Levels.ContainsKey(d.BacklightName) && Levels.GetValueOrDefault(d.SoftwareName, 100) == 100;

    public void Remember(Display d, int level)
    {
        if (d.Backend != null) Levels.Remove(d.SoftwareName); // it answers again
        if (AtNight.Contains(d.SaveName)) { NightLevels[d.SaveName] = level; return; }
        foreach (var old in Levels.Keys.Where(k => IsOldName(k, d)).ToList()) Levels.Remove(old);
        Levels[d.SaveName] = level;
    }

    /// Version 1.0.0 saved levels under the screen's whole path.
    static bool IsOldName(string key, Display d) => key.StartsWith(@"\\?\DISPLAY#" + d.Model + "#", StringComparison.OrdinalIgnoreCase);

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.SettingsFile)) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Paths.SettingsDir);
            File.WriteAllText(Paths.SettingsFile, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
    }
}

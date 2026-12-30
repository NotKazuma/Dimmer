using System.Text.Json;
namespace Dimmer;

public sealed class Settings
{
    /// Levels of the screens dimmed by software. Backlights remember their own.
    public Dictionary<string, int> Levels { get; set; } = [];
    public bool StayInTray { get; set; } = true;
    public bool Shortcuts { get; set; } = true;

    /// An old entry at 100 is skipped: 1.0.0 also wrote those by itself, after a USB adapter had moved.
    public int LevelOf(Display d) =>
        Levels.TryGetValue(d.SaveName, out int level) ? level : Levels.LastOrDefault(l => IsOldName(l.Key, d) && l.Value < 100, new("", 100)).Value;

    public void Remember(Display d, int level)
    {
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

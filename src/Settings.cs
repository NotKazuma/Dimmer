using System.Text.Json;
namespace Dimmer;

public sealed class Settings
{
    /// Levels of the screens dimmed by software. Backlights remember their own.
    public Dictionary<string, int> Levels { get; set; } = [];
    public bool StayInTray { get; set; } = true;
    public bool Shortcuts { get; set; } = true;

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

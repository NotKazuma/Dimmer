using System.ComponentModel;
namespace Dimmer;

/// What one slider shows and moves: a screen, or all of them.
public interface ISlider : INotifyPropertyChanged
{
    string Name { get; }
    /// The word under the slider.
    string Method { get; }
    int Level { get; set; }
}

/// Moves every screen at once. It shows the brightest one's level, and the others keep their share of it.
public sealed class AllScreens : ISlider
{
    readonly IReadOnlyList<ISlider> screens;
    double[]? shares; // kept until a screen is moved by itself, so going down to 0 and back up loses nothing
    bool moving;
    int level;

    public AllScreens(IReadOnlyList<ISlider> screens)
    {
        this.screens = screens;
        level = screens.Max(s => s.Level);
        foreach (var s in screens) s.PropertyChanged += (_, e) =>
        {
            if (moving || e.PropertyName != nameof(Level)) return;
            shares = null;
            Show(screens.Max(x => x.Level));
        };
    }

    public string Name => "All";
    public string Method => "Together";
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Level
    {
        get => level;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (value == level) return;
            shares ??= [.. screens.Select(s => level == 0 ? 1 : (double)s.Level / level)];
            moving = true;
            for (int i = 0; i < screens.Count; i++) screens[i].Level = (int)Math.Round(value * shares[i]);
            moving = false;
            Show(value);
        }
    }

    void Show(int value) { level = value; PropertyChanged?.Invoke(this, new(nameof(Level))); }
}

namespace Dimmer;

/// How a slider level becomes a backlight setting, darkness, or both.
public static class Curve
{
    /// The overlay never gets darker than this, whatever Opacity returns, so a screen can't go fully black.
    public const double MaxOpacity = 0.9;

    /// On screens with a real backlight, this level is the lowest the backlight goes. Below it the overlay takes over.
    public const int BacklightFloor = 20;

    /// level: 0 (darkest) to 100 (untouched). Returns the opacity of the black overlay: 0 is clear, 1 is black.
    public static double Opacity(int level) => OpacityForLight(level / 100.0);

    public static double SafeOpacity(int level) => Math.Clamp(Opacity(level), 0, MaxOpacity);

    /// The backlight setting, 0 to 100, for a slider level. The backlight goes first because it keeps the contrast.
    public static int Backlight(int level) => Math.Max(0, (int)Math.Round((level - BacklightFloor) * 100.0 / (100 - BacklightFloor)));

    public static int LevelForBacklight(int backlight) => BacklightFloor + (int)Math.Round(backlight * (100 - BacklightFloor) / 100.0);

    /// The overlay on top of a backlight that is already at its lowest. It keeps 5% of that light, so the screen stays readable.
    public static double ExtraDark(int level) => level >= BacklightFloor ? 0 : OpacityForLight(0.05 + 0.95 * level / BacklightFloor);

    // A backlight at 50 gives about half the light. Half the pixel value gives only about 22%, because a monitor's
    // light follows value^2.2. Undoing that power makes the same level look alike on both kinds of screen.
    static double OpacityForLight(double light) => 1 - Math.Pow(light, 1 / 2.2);
}

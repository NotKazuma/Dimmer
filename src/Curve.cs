namespace Dimmer;

/// How a slider level becomes darkness on screens that only have software dimming.
public static class Curve
{
    /// The overlay never gets darker than this, whatever Opacity returns, so a screen can't go fully black.
    public const double MaxOpacity = 0.9;

    /// level: 0 (darkest) to 100 (untouched). Returns the opacity of the black overlay: 0 is clear, 1 is black.
    public static double Opacity(int level)
    {
        // A backlight at 50 gives about half the light. Half the pixel value gives only about 22%, because a monitor's
        // light follows value^2.2. Undoing that power makes the same level look alike on both kinds of screen.
        double pixelsKept = Math.Pow(level / 100.0, 1 / 2.2);
        return 1 - pixelsKept;
    }

    public static double SafeOpacity(int level) => Math.Clamp(Opacity(level), 0, MaxOpacity);
}

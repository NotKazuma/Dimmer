using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Dimmer;

/// Shows the new level for a moment when a shortcut key changes it, on the screen that changed.
public partial class Meter : Window
{
    const double Full = 214; // the width of the lit strip
    AnimationTimeline? fade;

    public Meter()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var window = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(window, Native.ExStyle, Native.GetWindowLong(window, Native.ExStyle) | Native.ClickThrough);
        };
    }

    public void Fill(ISlider screen)
    {
        ScreenName.Text = screen.Name;
        Number.Text = screen.Level.ToString();
        Unlit.Width = Full * (100 - screen.Level) / 100;
    }

    public void ShowFor(Screen screen)
    {
        Fill(screen);
        if (!IsVisible) { BeginAnimation(OpacityProperty, null); Opacity = 0; Show(); } // unseen until it is in place
        MoveTo(screen.Display.Bounds);
        screen.BringBackOnTop(); // keeps the overlay above the meter, so the meter isn't a bright flash on a dark screen

        var thisFade = new DoubleAnimationUsingKeyFrames { KeyFrames = {
            new DiscreteDoubleKeyFrame(1, TimeSpan.Zero), new DiscreteDoubleKeyFrame(1, TimeSpan.FromSeconds(1.2)), new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(1.4)) } };
        thisFade.Completed += (_, _) => { if (fade == thisFade) Hide(); };
        fade = thisFade;
        BeginAnimation(OpacityProperty, thisFade);
    }

    /// Near the bottom of the screen, in the middle.
    void MoveTo(Native.Rect area)
    {
        var window = new WindowInteropHelper(this).Handle;
        // Twice, because arriving on a screen with another scale changes the meter's size.
        for (int i = 0; i < 2; i++)
        {
            var scale = VisualTreeHelper.GetDpi(this);
            int w = (int)(Width * scale.DpiScaleX), h = (int)(Height * scale.DpiScaleY);
            Native.SetWindowPos(window, Native.Topmost, (area.Left + area.Right - w) / 2, area.Bottom - h - (area.Bottom - area.Top) / 10, 0, 0, Native.NoActivate | Native.NoSize);
        }
    }
}

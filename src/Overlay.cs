using System.Windows.Forms;
namespace Dimmer;

/// A black, see-through window over one screen that clicks pass straight through.
/// Windows blends it in while drawing the desktop, so it works on any screen and costs next to nothing.
sealed class Overlay : Form
{
    readonly Native.Rect area;

    public Overlay(Native.Rect area)
    {
        this.area = area;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = System.Drawing.Color.Black;
        Opacity = 0;
        Text = "Dimmer overlay";
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x8000000; // layered, click-through, not in Alt+Tab, on top, never focused
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x2E0) return; // DPI changed: the size is already in real pixels
        base.WndProc(ref m);
    }

    public void SetLevel(int level)
    {
        Opacity = Curve.SafeOpacity(level);
        if (Opacity == 0) { Hide(); return; }
        if (!Visible) Show();
        Native.SetWindowPos(Handle, Native.Topmost, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top, Native.NoActivate);
    }

    /// Other always-on-top windows, such as the taskbar, move above the overlay when they're used.
    public void BringBackOnTop()
    {
        if (Visible) Native.SetWindowPos(Handle, Native.Topmost, 0, 0, 0, 0, Native.NoActivate | Native.NoMove | Native.NoSize);
    }
}

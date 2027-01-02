namespace Dimmer;

/// A key combination. Modifiers use the values RegisterHotKey wants, and Key is a Windows virtual key code.
public readonly record struct Shortcut(uint Modifiers, uint Key)
{
    public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;

    /// Without one of these, the shortcut would take away a key people type with.
    public static bool Allowed(uint modifiers) => (modifiers & (Ctrl | Alt | Win)) != 0;

    public override string ToString() => Held(Modifiers) + KeyName(Key);

    /// "Ctrl+Alt+Page Up / Page Down" when both use the same modifiers.
    public static string Pair(Shortcut a, Shortcut b) => $"{a} / {(a.Modifiers == b.Modifiers ? KeyName(b.Key) : b.ToString())}";

    static string Held(uint m) => string.Concat(new[] { (Win, "Win+"), (Ctrl, "Ctrl+"), (Alt, "Alt+"), (Shift, "Shift+") }.Where(x => (m & x.Item1) != 0).Select(x => x.Item2));

    /// The name on the user's own keyboard layout.
    static string KeyName(uint key)
    {
        // Page Up, the arrows and their neighbours share scan codes with the number pad. Bit 24 tells them apart.
        bool extended = key is >= 0x21 and <= 0x28 or 0x2D or 0x2E or 0x6F;
        int scan = (int)(Native.MapVirtualKey(key, 0) & 0xFF) << 16 | (extended ? 1 << 24 : 0);
        var name = new char[64];
        int n = Native.GetKeyNameText(scan, name, name.Length);
        return n > 0 ? new(name, 0, n) : $"Key {key}";
    }
}

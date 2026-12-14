namespace ScrollShot.Core;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>
/// A global hotkey such as "F9" (single key, the default) or "Alt+F12" (modifier combo). Parsed from the settings file.
/// A single key without modifiers is accepted only for function keys F1-F24: a bare letter or digit as a global
/// hotkey would break normal typing.
/// </summary>
public sealed record HotkeyCombo(HotkeyModifiers Modifiers, uint VirtualKey)
{
    private const uint VkF1 = 0x70;
    private const uint VkF24 = 0x87;

    public static bool IsFunctionKey(uint vk) => vk is >= VkF1 and <= VkF24;

    public static bool TryParse(string? text, out HotkeyCombo combo)
    {
        combo = new HotkeyCombo(HotkeyModifiers.None, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;

        var mods = HotkeyModifiers.None;
        uint vk = 0;
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= HotkeyModifiers.Control; break;
                case "alt": mods |= HotkeyModifiers.Alt; break;
                case "shift": mods |= HotkeyModifiers.Shift; break;
                case "win": mods |= HotkeyModifiers.Win; break;
                default:
                    if (vk != 0 || !TryParseKey(raw, out vk)) return false;
                    break;
            }
        }
        if (vk == 0) return false;
        if (mods == HotkeyModifiers.None && !IsFunctionKey(vk)) return false;
        combo = new HotkeyCombo(mods, vk);
        return true;
    }

    private static bool TryParseKey(string name, out uint vk)
    {
        vk = 0;
        if (name.Length == 1)
        {
            var c = char.ToUpperInvariant(name[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') { vk = c; return true; }
            return false;
        }
        if (name.Length is 2 or 3 && (name[0] is 'F' or 'f') && int.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 24)
        {
            vk = VkF1 + (uint)(n - 1);
            return true;
        }
        return false;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(IsFunctionKey(VirtualKey) ? $"F{VirtualKey - VkF1 + 1}" : ((char)VirtualKey).ToString());
        return string.Join("+", parts);
    }
}

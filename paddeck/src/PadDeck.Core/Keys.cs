namespace PadDeck.Core;

/// <summary>Turns "ctrl+shift+s" into Windows virtual-key codes.</summary>
public static class KeyCombo
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 0x11, ["control"] = 0x11, ["shift"] = 0x10, ["alt"] = 0x12, ["win"] = 0x5B, ["windows"] = 0x5B,
        ["enter"] = 0x0D, ["return"] = 0x0D, ["tab"] = 0x09, ["esc"] = 0x1B, ["escape"] = 0x1B, ["space"] = 0x20,
        ["backspace"] = 0x08, ["delete"] = 0x2E, ["del"] = 0x2E, ["insert"] = 0x2D, ["ins"] = 0x2D,
        ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["pgup"] = 0x21, ["pagedown"] = 0x22, ["pgdn"] = 0x22,
        ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["printscreen"] = 0x2C, ["prtsc"] = 0x2C, ["pause"] = 0x13, ["capslock"] = 0x14, ["apps"] = 0x5D,
        ["plus"] = 0xBB, ["="] = 0xBB, ["minus"] = 0xBD, ["-"] = 0xBD, ["comma"] = 0xBC, [","] = 0xBC,
        ["period"] = 0xBE, ["."] = 0xBE, ["/"] = 0xBF, [";"] = 0xBA, ["["] = 0xDB, ["]"] = 0xDD,
        ["`"] = 0xC0, ["'"] = 0xDE, ["\\"] = 0xDC,
    };

    public static bool IsModifier(ushort vk) => vk is 0x10 or 0x11 or 0x12 or 0x5B;

    /// <exception cref="FormatException">The text is not a usable key combination.</exception>
    public static ushort[] Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException(Lang.L("단축키가 비어 있습니다", "The shortcut is empty"));
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length > 6) throw new FormatException(Lang.L("단축키에 키가 너무 많습니다", "The shortcut has too many keys"));
        var keys = new List<ushort>();
        foreach (var part in parts)
        {
            ushort vk;
            if (part.Length == 1 && char.IsAsciiLetterOrDigit(part[0])) vk = char.ToUpperInvariant(part[0]);
            else if (part.Length is 2 or 3 && (part[0] is 'f' or 'F') && int.TryParse(part.AsSpan(1), out var n) && n is >= 1 and <= 24)
                vk = (ushort)(0x70 + n - 1);
            else if (!Named.TryGetValue(part, out vk))
                throw new FormatException(Lang.L($"알 수 없는 키 '{part}'", $"Unknown key '{part}'"));
            if (keys.Contains(vk)) throw new FormatException(Lang.L($"'{part}' 키가 두 번 들어 있습니다", $"Key '{part}' appears twice"));
            keys.Add(vk);
        }
        if (keys.TrueForAll(IsModifier) && !(keys.Count == 1 && keys[0] == 0x5B))
            throw new FormatException(Lang.L("ctrl, shift, alt 만으로는 단축키가 되지 않습니다", "ctrl, shift and alt alone do not make a shortcut"));
        // Modifiers go down first whatever order they were typed in.
        return keys.OrderBy(k => IsModifier(k) ? 0 : 1).ToArray();
    }
}

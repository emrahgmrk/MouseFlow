namespace MouseFlow.Core;

/// <summary>Ayrıştırılmış tuş kombinasyonu: değiştiriciler + ana tuş.</summary>
internal sealed class KeyGesture
{
    public List<ushort> Modifiers { get; } = new(); // VK_CONTROL/SHIFT/MENU/LWIN
    public ushort MainKey { get; set; }
    public bool MainKeyExtended { get; set; }
    public bool HasMainKey { get; set; }

    // Sanal tuş sabitleri
    public const ushort VK_CONTROL = 0x11;
    public const ushort VK_SHIFT = 0x10;
    public const ushort VK_MENU = 0x12;   // Alt
    public const ushort VK_LWIN = 0x5B;

    private static readonly HashSet<ushort> ExtendedKeys = new()
    {
        0x25, 0x26, 0x27, 0x28, // ok tuşları
        0x21, 0x22, 0x23, 0x24, // PageUp/Down, End, Home
        0x2D, 0x2E,             // Insert, Delete
        VK_LWIN,
    };

    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enter"] = 0x0D, ["return"] = 0x0D,
        ["esc"] = 0x1B, ["escape"] = 0x1B,
        ["tab"] = 0x09, ["space"] = 0x20, ["spacebar"] = 0x20,
        ["backspace"] = 0x08, ["back"] = 0x08,
        ["delete"] = 0x2E, ["del"] = 0x2E,
        ["insert"] = 0x2D, ["ins"] = 0x2D,
        ["home"] = 0x24, ["end"] = 0x23,
        ["pageup"] = 0x21, ["pgup"] = 0x21,
        ["pagedown"] = 0x22, ["pgdn"] = 0x22,
        ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["printscreen"] = 0x2C, ["prtsc"] = 0x2C,
        ["plus"] = 0xBB, ["minus"] = 0xBD,
    };

    /// <summary>
    /// "Ctrl+Shift+T" gibi bir metni ayrıştırır. Başarısızsa null döner.
    /// </summary>
    public static KeyGesture? Parse(string? gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture))
            return null;

        var result = new KeyGesture();
        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries
                                        | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return null;

        foreach (var raw in parts)
        {
            var token = raw.Trim();
            switch (token.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                case "ctl":
                    result.Modifiers.Add(VK_CONTROL);
                    continue;
                case "shift":
                    result.Modifiers.Add(VK_SHIFT);
                    continue;
                case "alt":
                case "menu":
                    result.Modifiers.Add(VK_MENU);
                    continue;
                case "win":
                case "windows":
                case "meta":
                case "cmd":
                    result.Modifiers.Add(VK_LWIN);
                    continue;
            }

            // Ana tuş (kombinasyonda yalnızca biri olabilir)
            if (result.HasMainKey)
                return null; // birden fazla ana tuş: geçersiz

            var vk = ResolveKey(token);
            if (vk == null)
                return null;

            result.MainKey = vk.Value;
            result.MainKeyExtended = ExtendedKeys.Contains(vk.Value);
            result.HasMainKey = true;
        }

        return result.HasMainKey || result.Modifiers.Count > 0 ? result : null;
    }

    private static ushort? ResolveKey(string token)
    {
        if (token.Length == 1)
        {
            char c = char.ToUpperInvariant(token[0]);
            if (c >= 'A' && c <= 'Z') return c;
            if (c >= '0' && c <= '9') return c;
        }

        // F1..F24
        if ((token.Length == 2 || token.Length == 3)
            && (token[0] == 'F' || token[0] == 'f')
            && int.TryParse(token.AsSpan(1), out int fn)
            && fn is >= 1 and <= 24)
        {
            return (ushort)(0x70 + (fn - 1));
        }

        return Named.TryGetValue(token, out var vk) ? vk : null;
    }
}

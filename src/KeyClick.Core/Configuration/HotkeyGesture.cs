namespace KeyClick.Core.Configuration;

/// <summary>
/// Represents a global hotkey combination (modifiers + virtual key).
/// </summary>
public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>Gets the default KeyClick activation gesture (Ctrl+Shift+Space).</summary>
    public static HotkeyGesture Default => new(HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x20);

    /// <summary>Formats the gesture as a human-readable string such as "Ctrl+Shift+Space".</summary>
    public override string ToString()
    {
        List<string> parts = [];
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(FormatVirtualKey(VirtualKey));
        return string.Join('+', parts);
    }

    /// <summary>Parses a hotkey string like "Ctrl+Shift+Space" or "Alt+K".</summary>
    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] tokens = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
        {
            return false;
        }

        HotkeyModifiers modifiers = HotkeyModifiers.None;
        int? virtualKey = null;

        foreach (string token in tokens)
        {
            if (TryParseModifier(token, out HotkeyModifiers mod))
            {
                modifiers |= mod;
            }
            else if (virtualKey is null && TryParseVirtualKey(token, out int vk))
            {
                virtualKey = vk;
            }
            else
            {
                return false;
            }
        }

        if (modifiers == HotkeyModifiers.None || virtualKey is null)
        {
            return false;
        }

        gesture = new HotkeyGesture(modifiers, virtualKey.Value);
        return true;
    }

    private static bool TryParseModifier(string token, out HotkeyModifiers modifier)
    {
        switch (token.ToUpperInvariant())
        {
            case "CTRL":
            case "CONTROL":
                modifier = HotkeyModifiers.Control;
                return true;
            case "SHIFT":
                modifier = HotkeyModifiers.Shift;
                return true;
            case "ALT":
                modifier = HotkeyModifiers.Alt;
                return true;
            case "WIN":
            case "WINDOWS":
                modifier = HotkeyModifiers.Win;
                return true;
            default:
                modifier = HotkeyModifiers.None;
                return false;
        }
    }

    private static bool TryParseVirtualKey(string token, out int virtualKey)
    {
        string upper = token.ToUpperInvariant();
        if (upper.Length == 1)
        {
            char c = upper[0];
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                virtualKey = c;
                return true;
            }
        }

        if (upper.StartsWith('F') && int.TryParse(upper.AsSpan(1), out int fNum) && fNum is >= 1 and <= 24)
        {
            virtualKey = 0x70 + (fNum - 1);
            return true;
        }

        switch (upper)
        {
            case "SPACE":
                virtualKey = 0x20;
                return true;
            case "ENTER":
            case "RETURN":
                virtualKey = 0x0D;
                return true;
            case "TAB":
                virtualKey = 0x09;
                return true;
            case "BACKSPACE":
            case "BACK":
                virtualKey = 0x08;
                return true;
            case "INSERT":
                virtualKey = 0x2D;
                return true;
            case "DELETE":
            case "DEL":
                virtualKey = 0x2E;
                return true;
            case "HOME":
                virtualKey = 0x24;
                return true;
            case "END":
                virtualKey = 0x23;
                return true;
            case "PAGEUP":
            case "PRIOR":
                virtualKey = 0x21;
                return true;
            case "PAGEDOWN":
            case "NEXT":
                virtualKey = 0x22;
                return true;
            case "OEM3":
            case "GRAVE":
            case "`":
                virtualKey = 0xC0;
                return true;
            case "SEMICOLON":
            case ";":
                virtualKey = 0xBA;
                return true;
            default:
                virtualKey = 0;
                return false;
        }
    }

    private static string FormatVirtualKey(int virtualKey)
    {
        if (virtualKey is >= 'A' and <= 'Z' or >= '0' and <= '9')
        {
            return ((char)virtualKey).ToString();
        }

        if (virtualKey is >= 0x70 and <= 0x87)
        {
            return $"F{virtualKey - 0x70 + 1}";
        }

        return virtualKey switch
        {
            0x20 => "Space",
            0x0D => "Enter",
            0x09 => "Tab",
            0x08 => "Backspace",
            0x2D => "Insert",
            0x2E => "Delete",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0xC0 => "Grave",
            0xBA => "Semicolon",
            _ => $"0x{virtualKey:X2}"
        };
    }
}

/// <summary>
/// Modifier key bitmask compatible with Win32 RegisterHotKey modifiers.
/// </summary>
[Flags]
public enum HotkeyModifiers : uint
{
    None = 0x0000,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}

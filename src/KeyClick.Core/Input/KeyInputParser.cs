using System.Threading;

namespace KeyClick.Core.Input;

/// <summary>
/// High-level action derived from a virtual key event during an active selection session.
/// </summary>
public enum KeyActionKind
{
    /// <summary>Modifier-only key or unrelated event that should be ignored without ending the session.</summary>
    Ignore = 0,
    /// <summary>An A-Z letter used to advance hint matching (key event suppressed).</summary>
    AlphabetChar = 1,
    /// <summary>Backspace removes the last typed hint character (key event suppressed).</summary>
    Backspace = 2,
    /// <summary>Esc cancels the active session (key event suppressed).</summary>
    Cancel = 3,
    /// <summary>Non-hint key or modified shortcut cancels the session and passes through to the target app.</summary>
    PassThroughAndCancel = 4,
    /// <summary>The configured context-menu mode key toggles the mode during hint selection.</summary>
    ToggleContextMenuMode = 5
}

/// <summary>
/// Parsed virtual key action.
/// </summary>
public readonly record struct KeyAction(KeyActionKind Kind, char Letter = '\0');

/// <summary>
/// Translates Win32 virtual key codes and modifier state into hint-input actions independent of IME state.
/// </summary>
public interface IKeyInputParser
{
    KeyAction Parse(int virtualKeyCode, bool ctrlDown, bool altDown, bool winDown);
    void UpdateContextMenuModeKey(string keyName);
}

/// <summary>
/// Default virtual-key-based parser supporting case-insensitive A-Z, Backspace, Esc, and a configurable context-menu key.
/// </summary>
public sealed class KeyInputParser : IKeyInputParser
{
    private const int VkBack = 0x08;
    private const int VkEscape = 0x1B;
    private const int VkTab = 0x09;
    private const int VkF1 = 0x70;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12; // Alt
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const int VkLShift = 0xA0;
    private const int VkRShift = 0xA1;
    private const int VkLControl = 0xA2;
    private const int VkRControl = 0xA3;
    private const int VkLMenu = 0xA4;
    private const int VkRMenu = 0xA5;
    private int _contextMenuModeVirtualKey;

    public KeyInputParser(string contextMenuModeKey = "Tab")
    {
        UpdateContextMenuModeKey(contextMenuModeKey);
    }

    public void UpdateContextMenuModeKey(string keyName)
    {
        if (!TryGetContextMenuModeVirtualKey(keyName, out int virtualKeyCode))
        {
            throw new ArgumentException("Context menu mode key must be Tab or F2-F12.", nameof(keyName));
        }

        Volatile.Write(ref _contextMenuModeVirtualKey, virtualKeyCode);
    }

    public static bool TryGetContextMenuModeVirtualKey(string? keyName, out int virtualKeyCode)
    {
        virtualKeyCode = 0;
        if (string.IsNullOrWhiteSpace(keyName))
        {
            return false;
        }

        string normalized = keyName.Trim().ToUpperInvariant();
        if (normalized == "TAB")
        {
            virtualKeyCode = VkTab;
            return true;
        }

        if (normalized.Length == 2 &&
            normalized[0] == 'F' &&
            int.TryParse(normalized.AsSpan(1), out int functionKey) &&
            functionKey is >= 2 and <= 12)
        {
            virtualKeyCode = VkF1 + functionKey - 1;
            return true;
        }

        return false;
    }

    public KeyAction Parse(int virtualKeyCode, bool ctrlDown, bool altDown, bool winDown)
    {
        // Bare modifier transitions (e.g., releasing Ctrl+Shift right after the activation hotkey)
        // must not cancel the session prematurely.
        if (IsModifierVirtualKey(virtualKeyCode))
        {
            return new KeyAction(KeyActionKind.Ignore);
        }

        if (virtualKeyCode == VkEscape)
        {
            return new KeyAction(KeyActionKind.Cancel);
        }

        // Any shortcut involving Ctrl, Alt, or Win should cancel selection and let the OS/target app handle it.
        if (ctrlDown || altDown || winDown)
        {
            return new KeyAction(KeyActionKind.PassThroughAndCancel);
        }

        if (virtualKeyCode == Volatile.Read(ref _contextMenuModeVirtualKey))
        {
            return new KeyAction(KeyActionKind.ToggleContextMenuMode);
        }

        if (virtualKeyCode == VkBack)
        {
            return new KeyAction(KeyActionKind.Backspace);
        }

        if (virtualKeyCode is >= 'A' and <= 'Z')
        {
            return new KeyAction(KeyActionKind.AlphabetChar, (char)virtualKeyCode);
        }

        return new KeyAction(KeyActionKind.PassThroughAndCancel);
    }

    public static bool IsModifierVirtualKey(int virtualKeyCode) =>
        virtualKeyCode is VkShift or VkControl or VkMenu
            or VkLWin or VkRWin
            or VkLShift or VkRShift
            or VkLControl or VkRControl
            or VkLMenu or VkRMenu;
}

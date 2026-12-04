using System.ComponentModel;
using System.Runtime.InteropServices;
using KeyClick.App.Interop;
using KeyClick.Core.Configuration;
using KeyClick.Core.Input;

namespace KeyClick.App.Input;

/// <summary>
/// Hosts a dedicated Win32 message-pump thread for <c>RegisterHotKey</c> and <c>WH_KEYBOARD_LL</c>,
/// keeping input handling completely isolated from WPF UI rendering.
/// </summary>
public sealed class InputThreadHost : IDisposable
{
    private const int HotkeyId = 0x4B43; // "KC"
    private const uint WmAppRegisterHotkey = NativeMethods.WmApp + 1;
    private const uint WmAppUnregisterHotkey = NativeMethods.WmApp + 2;
    private const uint WmAppArmHook = NativeMethods.WmApp + 3;
    private const uint WmAppDisarmHook = NativeMethods.WmApp + 4;
    private const uint WmAppQuit = NativeMethods.WmApp + 5;

    private readonly IKeyInputParser _keyInputParser;
    private readonly ManualResetEventSlim _readyEvent = new(false);
    private readonly Thread _thread;

    // Accessed only on the dedicated input thread unless noted.
    private nint _hwnd;
    private nint _hookHandle;
    private NativeMethods.WndProcDelegate? _wndProcDelegate;
    private NativeMethods.LowLevelKeyboardProc? _hookProcDelegate;
    private HotkeyGesture? _registeredHotkeyGesture;
    private readonly HashSet<int> _suppressedDownKeys = [];

    private volatile bool _selectionHookArmed;
    private volatile bool _disposed;

    private TaskCompletionSource<bool>? _pendingHotkeyResult;

    public InputThreadHost(IKeyInputParser keyInputParser)
    {
        _keyInputParser = keyInputParser;
        _thread = new Thread(RunMessageLoop)
        {
            Name = "KeyClick.InputThread",
            IsBackground = true
        };
        _thread.Start();
        _readyEvent.Wait();
    }

    public event Action? HotkeyPressed;
    public event Action<KeyAction>? KeyActionReceived;
    public event Action<string>? HookErrorOccurred;

    public bool IsHookInstalled => _hookHandle != 0;

    public void UpdateContextMenuModeKey(string keyName) =>
        _keyInputParser.UpdateContextMenuModeKey(keyName);

    /// <summary>
    /// Registers or replaces the global hotkey on the input thread.
    /// </summary>
    public async Task<(bool Success, string? ErrorMessage)> RegisterHotkeyAsync(HotkeyGesture gesture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingHotkeyResult = tcs;

        nint wParam = unchecked((nint)((uint)gesture.Modifiers | NativeMethods.ModNoRepeat));
        nint lParam = gesture.VirtualKey;
        NativeMethods.PostMessage(_hwnd, WmAppRegisterHotkey, wParam, lParam);

        bool success = await tcs.Task.ConfigureAwait(false);
        return success
            ? (true, null)
            : (false, $"Could not register hotkey '{gesture}'. It may already be in use by another application.");
    }

    public void UnregisterHotkey()
    {
        if (!_disposed && _hwnd != 0)
        {
            NativeMethods.PostMessage(_hwnd, WmAppUnregisterHotkey, 0, 0);
        }
    }

    public void ArmSelectionHook()
    {
        if (_disposed || _hwnd == 0)
        {
            return;
        }

        _selectionHookArmed = true;
        NativeMethods.PostMessage(_hwnd, WmAppArmHook, 0, 0);
    }

    public void DisarmSelectionHook()
    {
        _selectionHookArmed = false;
        if (!_disposed && _hwnd != 0)
        {
            NativeMethods.PostMessage(_hwnd, WmAppDisarmHook, 0, 0);
        }
    }

    private void RunMessageLoop()
    {
        string className = $"KeyClickInputMsg_{Environment.ProcessId}_{Guid.NewGuid():N}";
        nint hInstance = NativeMethods.GetModuleHandle(null);
        _wndProcDelegate = WndProc;
        _hookProcDelegate = HookCallback;

        NativeMethods.WNDCLASSEXW wndClass = new()
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance = hInstance,
            lpszClassName = className
        };

        ushort atom = NativeMethods.RegisterClassEx(in wndClass);
        if (atom == 0)
        {
            _readyEvent.Set();
            return;
        }

        // Message-only window (HWND_MESSAGE = -3)
        _hwnd = NativeMethods.CreateWindowEx(
            0,
            className,
            "KeyClickInputHost",
            0,
            0,
            0,
            0,
            0,
            new nint(-3),
            0,
            hInstance,
            0);

        _readyEvent.Set();
        if (_hwnd == 0)
        {
            return;
        }

        while (NativeMethods.GetMessage(out NativeMethods.MSG msg, 0, 0, 0) > 0)
        {
            NativeMethods.TranslateMessage(in msg);
            NativeMethods.DispatchMessage(in msg);
        }

        DisarmHookOnInputThread();
        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        NativeMethods.DestroyWindow(_hwnd);
        _hwnd = 0;
    }

    private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WmHotKey when wParam == HotkeyId:
                HotkeyPressed?.Invoke();
                return 0;

            case WmAppRegisterHotkey:
                NativeMethods.UnregisterHotKey(hWnd, HotkeyId);
                uint modifiers = unchecked((uint)wParam.ToInt64());
                uint vk = unchecked((uint)lParam.ToInt64());
                bool ok = NativeMethods.RegisterHotKey(hWnd, HotkeyId, modifiers, vk);
                _registeredHotkeyGesture = ok
                    ? new HotkeyGesture((HotkeyModifiers)(modifiers & 0x0F), unchecked((int)vk))
                    : null;
                _pendingHotkeyResult?.TrySetResult(ok);
                return 0;

            case WmAppUnregisterHotkey:
                NativeMethods.UnregisterHotKey(hWnd, HotkeyId);
                _registeredHotkeyGesture = null;
                return 0;

            case WmAppArmHook:
                ArmHookOnInputThread();
                return 0;

            case WmAppDisarmHook:
                DisarmHookOnInputThread();
                return 0;

            case WmAppQuit:
                DisarmHookOnInputThread();
                NativeMethods.UnregisterHotKey(hWnd, HotkeyId);
                NativeMethods.DestroyWindow(hWnd);
                return 0;
        }

        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void ArmHookOnInputThread()
    {
        if (!_selectionHookArmed || _hookHandle != 0 || _hookProcDelegate is null)
        {
            return;
        }

        _suppressedDownKeys.Clear();
        nint hMod = NativeMethods.GetModuleHandle(null);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WhKeyboardLl, _hookProcDelegate, hMod, 0);
        if (_hookHandle == 0)
        {
            int err = Marshal.GetLastWin32Error();
            _selectionHookArmed = false;
            HookErrorOccurred?.Invoke(new Win32Exception(err).Message);
        }
    }

    private void DisarmHookOnInputThread()
    {
        _selectionHookArmed = false;
        _suppressedDownKeys.Clear();
        if (_hookHandle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode < 0 || !_selectionHookArmed)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        NativeMethods.KBDLLHOOKSTRUCT data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        int vk = unchecked((int)data.vkCode);
        int msg = unchecked((int)wParam);
        bool isKeyDown = msg is NativeMethods.WmKeyDown or NativeMethods.WmSysKeyDown;
        bool isKeyUp = msg is NativeMethods.WmKeyUp or NativeMethods.WmSysKeyUp;

        if (isKeyUp)
        {
            // Suppress matching key-up for any key whose key-down was consumed by KeyClick.
            if (_suppressedDownKeys.Remove(vk))
            {
                return 1;
            }

            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (!isKeyDown)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        bool ctrlDown = NativeMethods.IsKeyDown(NativeMethods.VkControl);
        bool altDown = NativeMethods.IsKeyDown(NativeMethods.VkMenu);
        bool winDown = NativeMethods.IsKeyDown(NativeMethods.VkLWin) || NativeMethods.IsKeyDown(NativeMethods.VkRWin);

        if (IsRegisteredHotkeyDown(vk, ctrlDown, altDown, winDown))
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        KeyAction action = _keyInputParser.Parse(vk, ctrlDown, altDown, winDown);
        switch (action.Kind)
        {
            case KeyActionKind.Ignore:
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            case KeyActionKind.AlphabetChar:
            case KeyActionKind.Backspace:
            case KeyActionKind.Cancel:
            case KeyActionKind.ToggleContextMenuMode:
                _suppressedDownKeys.Add(vk);
                KeyActionReceived?.Invoke(action);
                return 1;

            case KeyActionKind.PassThroughAndCancel:
                _selectionHookArmed = false;
                KeyActionReceived?.Invoke(action);
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            default:
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }
    }

    private bool IsRegisteredHotkeyDown(int virtualKeyCode, bool ctrlDown, bool altDown, bool winDown)
    {
        if (_registeredHotkeyGesture is not HotkeyGesture gesture ||
            gesture.VirtualKey != virtualKeyCode)
        {
            return false;
        }

        HotkeyModifiers modifiers = HotkeyModifiers.None;
        if (ctrlDown)
        {
            modifiers |= HotkeyModifiers.Control;
        }

        if (NativeMethods.IsKeyDown(0x10))
        {
            modifiers |= HotkeyModifiers.Shift;
        }

        if (altDown)
        {
            modifiers |= HotkeyModifiers.Alt;
        }

        if (winDown)
        {
            modifiers |= HotkeyModifiers.Win;
        }

        return modifiers == gesture.Modifiers;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _selectionHookArmed = false;
        if (_hwnd != 0)
        {
            NativeMethods.PostMessage(_hwnd, WmAppQuit, 0, 0);
        }

        _thread.Join(1000);
        _readyEvent.Dispose();
    }
}

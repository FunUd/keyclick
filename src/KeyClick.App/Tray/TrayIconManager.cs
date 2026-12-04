using System.Runtime.InteropServices;
using System.Windows.Interop;
using KeyClick.App.Interop;

namespace KeyClick.App.Tray;

public enum TrayNotificationKind
{
    Info,
    Warning,
    Error
}

/// <summary>
/// Manages the Windows notification area (system tray) icon and balloon alerts using Win32 Shell_NotifyIconW.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private const uint TrayCallbackMessage = NativeMethods.WmApp + 101;
    private const uint IconId = 1;

    private readonly HwndSource _hwndSource;
    private readonly nint _hIcon;
    private string _hotkeyDisplay = "Ctrl+Shift+Space";
    private bool _added;
    private bool _disposed;

    public TrayIconManager()
    {
        HwndSourceParameters parameters = new("KeyClickTrayWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
        _hIcon = NativeMethods.LoadIcon(0, NativeMethods.IdiApplication);

        AddTrayIcon();
    }

    public event Action<TrayMenuCommand>? CommandSelected;

    public nint WindowHandle => _hwndSource.Handle;

    public void UpdateTooltip(string hotkeyText)
    {
        _hotkeyDisplay = hotkeyText;
        if (!_added || _disposed)
        {
            return;
        }

        NativeMethods.NOTIFYICONDATAW nid = CreateNotifyData();
        nid.uFlags = NativeMethods.NifTip;
        nid.szTip = Truncate($"KeyClick ({hotkeyText})", 127);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NimModify, ref nid);
    }

    public void ShowNotification(string title, string message, TrayNotificationKind kind = TrayNotificationKind.Info)
    {
        if (!_added || _disposed)
        {
            return;
        }

        NativeMethods.NOTIFYICONDATAW nid = CreateNotifyData();
        nid.uFlags = NativeMethods.NifInfo;
        nid.szInfoTitle = Truncate(title, 63);
        nid.szInfo = Truncate(message, 255);
        nid.dwInfoFlags = kind switch
        {
            TrayNotificationKind.Warning => NativeMethods.NiifWarning,
            TrayNotificationKind.Error => NativeMethods.NiifError,
            _ => NativeMethods.NiifInfo
        };

        NativeMethods.Shell_NotifyIcon(NativeMethods.NimModify, ref nid);
    }

    private void AddTrayIcon()
    {
        NativeMethods.NOTIFYICONDATAW nid = CreateNotifyData();
        nid.uFlags = NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip;
        nid.uCallbackMessage = TrayCallbackMessage;
        nid.hIcon = _hIcon;
        nid.szTip = Truncate($"KeyClick ({_hotkeyDisplay})", 127);

        _added = NativeMethods.Shell_NotifyIcon(NativeMethods.NimAdd, ref nid);
    }

    private NativeMethods.NOTIFYICONDATAW CreateNotifyData() =>
        new()
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATAW>(),
            hWnd = _hwndSource.Handle,
            uID = IconId,
            szTip = string.Empty,
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == TrayCallbackMessage)
        {
            int mouseMsg = unchecked((int)(lParam.ToInt64() & 0xFFFF));
            if (mouseMsg is NativeMethods.WmRButtonUp or NativeMethods.WmContextMenu or NativeMethods.WmLButtonUp)
            {
                TrayMenuCommand cmd = TrayMenu.ShowContextMenu(_hwndSource.Handle, _hotkeyDisplay);
                if (cmd != TrayMenuCommand.None)
                {
                    CommandSelected?.Invoke(cmd);
                }

                handled = true;
            }
        }

        return 0;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_added)
        {
            NativeMethods.NOTIFYICONDATAW nid = CreateNotifyData();
            NativeMethods.Shell_NotifyIcon(NativeMethods.NimDelete, ref nid);
            _added = false;
        }

        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
    }
}

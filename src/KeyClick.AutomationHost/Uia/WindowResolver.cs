using System.Runtime.InteropServices;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Resolves and validates Win32 window handles, process ownership, and visible screen bounds.
/// </summary>
public interface IWindowResolver
{
    bool TryResolveTargetWindow(nint hwnd, int expectedPid, out ScreenRect bounds, out string? failureReason);
    nint GetForegroundWindowHandle();
    int GetWindowProcessId(nint hwnd);
    bool IsWindowAlive(nint hwnd);
}

/// <summary>
/// Win32/DWM-backed implementation of <see cref="IWindowResolver"/>.
/// </summary>
public sealed partial class WindowResolver : IWindowResolver
{
    private const int DwmwaExtendedFrameBounds = 9;

    public bool TryResolveTargetWindow(nint hwnd, int expectedPid, out ScreenRect bounds, out string? failureReason)
    {
        bounds = default;
        failureReason = null;

        if (hwnd == 0 || !IsWindow(hwnd))
        {
            failureReason = "Target window handle is invalid or closed.";
            return false;
        }

        if (!IsWindowVisible(hwnd) || IsIconic(hwnd))
        {
            failureReason = "Target window is hidden or minimized.";
            return false;
        }

        int actualPid = GetWindowProcessId(hwnd);
        if (expectedPid > 0 && actualPid != expectedPid)
        {
            failureReason = $"Window process ID mismatch (expected {expectedPid}, actual {actualPid}).";
            return false;
        }

        if (!TryGetExtendedBounds(hwnd, out bounds) && !TryGetWindowRectBounds(hwnd, out bounds))
        {
            failureReason = "Unable to query target window bounds.";
            return false;
        }

        if (!bounds.IsValid)
        {
            failureReason = "Target window bounds are empty or invalid.";
            return false;
        }

        return true;
    }

    public nint GetForegroundWindowHandle() => GetForegroundWindow();

    public int GetWindowProcessId(nint hwnd)
    {
        if (hwnd == 0)
        {
            return 0;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        return unchecked((int)pid);
    }

    public bool IsWindowAlive(nint hwnd) => hwnd != 0 && IsWindow(hwnd) && IsWindowVisible(hwnd);

    private static bool TryGetExtendedBounds(nint hwnd, out ScreenRect bounds)
    {
        int hr = DwmGetWindowAttribute(hwnd, DwmwaExtendedFrameBounds, out RECT rect, Marshal.SizeOf<RECT>());
        if (hr == 0)
        {
            bounds = rect.ToScreenRect();
            return bounds.IsValid;
        }

        bounds = default;
        return false;
    }

    private static bool TryGetWindowRectBounds(nint hwnd, out ScreenRect bounds)
    {
        if (GetWindowRect(hwnd, out RECT rect))
        {
            bounds = rect.ToScreenRect();
            return bounds.IsValid;
        }

        bounds = default;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public ScreenRect ToScreenRect() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hWnd);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hWnd, out RECT lpRect);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
}

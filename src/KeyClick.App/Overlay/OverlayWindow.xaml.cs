using System.Windows;
using System.Windows.Interop;
using KeyClick.App.Interop;
using KeyClick.Contracts.Models;
using KeyClick.Core.Hint;

namespace KeyClick.App.Overlay;

/// <summary>
/// Transparent, click-through, non-activating WPF overlay window aligned to a target window.
/// </summary>
public partial class OverlayWindow : Window
{
    private readonly OverlayPositioner _positioner = new();
    private HwndSource? _hwndSource;
    private ScreenRect _currentWindowBoundsPx;
    private IReadOnlyList<HintAssignment> _currentAssignments = [];
    private bool _showControlTypeInDebug;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    public event Action? DpiChangedMidSession;

    public void ShowHints(
        ScreenRect windowBoundsPx,
        IReadOnlyList<HintAssignment> assignments,
        bool showControlTypeInDebug,
        string? statusText = null)
    {
        _currentWindowBoundsPx = windowBoundsPx;
        _currentAssignments = assignments;
        _showControlTypeInDebug = showControlTypeInDebug;

        if (!IsVisible)
        {
            // Position offscreen/tentatively first, then snap exact physical pixels via SetWindowPos.
            Show();
        }

        AlignToPhysicalBounds(windowBoundsPx);
        RenderHints(typedPrefix: string.Empty, isErrorFlash: false, statusText: statusText);
    }

    public void UpdatePrefix(string typedPrefix, bool isErrorFlash = false, string? statusText = null)
    {
        RenderHints(typedPrefix, isErrorFlash, statusText);
    }

    public void HideOverlay()
    {
        _currentAssignments = [];
        Renderer.UpdateState([], string.Empty, isErrorFlash: false);
        if (IsVisible)
        {
            Hide();
        }
    }

    private void RenderHints(string typedPrefix, bool isErrorFlash, string? statusText = null)
    {
        (double scaleX, double scaleY) = GetCurrentDpiScale();
        IReadOnlyList<PositionedHintBadge> layout = _positioner.ComputeLayout(
            _currentWindowBoundsPx,
            scaleX,
            scaleY,
            _currentAssignments,
            _showControlTypeInDebug);

        Renderer.UpdateState(layout, typedPrefix, isErrorFlash, statusText);
    }

    private void AlignToPhysicalBounds(ScreenRect boundsPx)
    {
        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0)
        {
            return;
        }

        NativeMethods.SetWindowPos(
            hwnd,
            new nint(-1), // HWND_TOPMOST
            (int)Math.Round(boundsPx.Left),
            (int)Math.Round(boundsPx.Top),
            (int)Math.Round(boundsPx.Width),
            (int)Math.Round(boundsPx.Height),
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
    }

    private (double ScaleX, double ScaleY) GetCurrentDpiScale()
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is { } target)
        {
            return (target.TransformToDevice.M11, target.TransformToDevice.M22);
        }

        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0)
        {
            uint dpi = NativeMethods.GetDpiForWindow(hwnd);
            if (dpi > 0)
            {
                double scale = dpi / 96.0;
                return (scale, scale);
            }
        }

        return (1.0, 1.0);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0)
        {
            return;
        }

        long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
        exStyle |= NativeMethods.WsExLayered
                 | NativeMethods.WsExTransparent
                 | NativeMethods.WsExNoActivate
                 | NativeMethods.WsExToolWindow;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new nint(exStyle));

        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProcHook);
    }

    private nint WndProcHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NativeMethods.WmDpiChanged && IsVisible)
        {
            DpiChangedMidSession?.Invoke();
        }

        return 0;
    }

    protected override void OnClosed(EventArgs e)
    {
        _hwndSource?.RemoveHook(WndProcHook);
        base.OnClosed(e);
    }
}

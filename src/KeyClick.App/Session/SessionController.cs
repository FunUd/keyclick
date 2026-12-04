using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using KeyClick.App.Diagnostics;
using KeyClick.App.Input;
using KeyClick.App.Interop;
using KeyClick.App.Ipc;
using KeyClick.App.Overlay;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;
using KeyClick.Core.Configuration;
using KeyClick.Core.Hint;
using KeyClick.Core.Input;
using KeyClick.Core.Session;

namespace KeyClick.App.Session;

/// <summary>
/// Coordinates global hotkeys, UIA worker IPC, hint generation/matching, keyboard hook, and WPF overlay.
/// </summary>
public sealed class SessionController : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly IAutomationHostClient _automationClient;
    private readonly InputThreadHost _inputHost;
    private readonly OverlayWindow _overlayWindow;
    private readonly ICandidateSorter _sorter;
    private readonly IHintGenerator _hintGenerator;
    private readonly IHintMatcher _hintMatcher;
    private readonly SessionStateMachine _stateMachine = new();
    private readonly DispatcherTimer _watchdogTimer;

    private AppSettings _settings;
    private string? _activeSessionId;
    private nint _targetHwnd;
    private int _targetPid;
    private ScreenRect _targetWindowBounds;
    private IReadOnlyList<HintAssignment> _assignments = [];
    private HintAssignment? _pendingActionChoice;
    private int _hintLength = 2;
    private string _typedPrefix = string.Empty;
    private DateTime _lastActivityUtc;
    private bool _continuousMode;
    private bool _contextMenuMode;
    private bool _disposed;

    private string SelectionStatus
    {
        get
        {
            string continuousStatus = _continuousMode
                ? $"Continuous ON ({_settings.Hotkey}: stop)"
                : $"{_settings.Hotkey}: continuous";
            string contextMenuStatus = _contextMenuMode
                ? $"{_settings.ContextMenuModeKey}: exit menu"
                : $"{_settings.ContextMenuModeKey}: menu";
            return $"{continuousStatus} | {contextMenuStatus}";
        }
    }

    private string CurrentOverlayStatus => _pendingActionChoice is null
        ? SelectionStatus
        : $"S: Select  O: Open | {SelectionStatus}";

    public SessionController(
        Dispatcher dispatcher,
        IAutomationHostClient automationClient,
        InputThreadHost inputHost,
        OverlayWindow overlayWindow,
        ICandidateSorter sorter,
        IHintGenerator hintGenerator,
        IHintMatcher hintMatcher,
        AppSettings initialSettings)
    {
        _dispatcher = dispatcher;
        _automationClient = automationClient;
        _inputHost = inputHost;
        _overlayWindow = overlayWindow;
        _sorter = sorter;
        _hintGenerator = hintGenerator;
        _hintMatcher = hintMatcher;
        _settings = initialSettings;

        _watchdogTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _watchdogTimer.Tick += OnWatchdogTick;

        _inputHost.HotkeyPressed += OnHotkeyPressed;
        _inputHost.KeyActionReceived += OnKeyActionReceived;
        _inputHost.HookErrorOccurred += OnHookErrorOccurred;
        _overlayWindow.DpiChangedMidSession += OnDpiChangedMidSession;
    }

    public event Action<string, string, bool>? StatusNotificationRequested;

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
    }

    public void TriggerSelectionSession()
    {
        _ = _dispatcher.InvokeAsync(StartSessionAsync);
    }

    public void CancelActiveSession()
    {
        _ = _dispatcher.InvokeAsync(() => CancelSessionAsync("Cancelled"));
    }

    private void OnHotkeyPressed()
    {
        _ = _dispatcher.InvokeAsync(HandleHotkeyAsync);
    }

    private async Task HandleHotkeyAsync()
    {
        switch (_stateMachine.CurrentState)
        {
            case SessionState.Idle:
                await StartSessionAsync().ConfigureAwait(true);
                return;

            case SessionState.ShowingHints:
            case SessionState.Filtering:
            case SessionState.ChoosingAction:
                _continuousMode = !_continuousMode;
                _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
                return;

            case SessionState.Executing:
                _continuousMode = false;
                return;

            default:
                await CancelSessionAsync("Toggled off").ConfigureAwait(true);
                return;
        }
    }

    private void OnKeyActionReceived(KeyAction action)
    {
        _ = _dispatcher.InvokeAsync(() => HandleKeyActionAsync(action));
    }

    private void OnHookErrorOccurred(string error)
    {
        _ = _dispatcher.InvokeAsync(async () =>
        {
            StatusNotificationRequested?.Invoke("KeyClick Hook Error", error, true);
            await CancelSessionAsync("Hook error").ConfigureAwait(true);
        });
    }

    private void OnDpiChangedMidSession()
    {
        _ = _dispatcher.InvokeAsync(() => CancelSessionAsync("DPI changed"));
    }

    private async Task StartSessionAsync()
    {
        if (_disposed)
        {
            return;
        }

        // Pressing hotkey while already selecting cancels the current session cleanly.
        if (_stateMachine.CurrentState != SessionState.Idle)
        {
            await CancelSessionAsync("Toggled off").ConfigureAwait(true);
            return;
        }

        string sessionId = Guid.NewGuid().ToString("N");
        if (!_stateMachine.TryBeginSession(sessionId))
        {
            return;
        }

        nint hwnd = NativeMethods.GetForegroundWindow();
        if (!IsEligibleTargetWindow(hwnd, out int pid, out ScreenRect windowBounds))
        {
            _continuousMode = false;
            _stateMachine.TryTransition(sessionId, SessionState.Idle);
            return;
        }

        _activeSessionId = sessionId;
        _targetHwnd = hwnd;
        _targetPid = pid;
        _targetWindowBounds = windowBounds;
        _typedPrefix = string.Empty;
        _assignments = [];
        _pendingActionChoice = null;
        _contextMenuMode = false;

        if (!_stateMachine.TryTransition(sessionId, SessionState.Scanning))
        {
            return;
        }

        ScanRequest request = new(
            sessionId,
            hwnd.ToInt64(),
            pid,
            _settings.MaxTraversalDepth,
            _settings.MaxVisitedNodes,
            _settings.MaxCandidates);

        Stopwatch scanStopwatch = Stopwatch.StartNew();
        ScanResult scanResult = await _automationClient.ScanAsync(
            request,
            TimeSpan.FromMilliseconds(_settings.ScanTimeoutMilliseconds)).ConfigureAwait(true);
        scanStopwatch.Stop();

        if (!ScanDiagnosticsLog.TryWrite(scanResult, scanStopwatch.ElapsedMilliseconds, out string? diagnosticsError))
        {
            StatusNotificationRequested?.Invoke(
                "KeyClick Diagnostics Error",
                diagnosticsError ?? "Scan diagnostics could not be saved.",
                true);
        }

        // Verify session wasn't cancelled while awaiting IPC.
        if (!string.Equals(_activeSessionId, sessionId, StringComparison.Ordinal) ||
            _stateMachine.CurrentState != SessionState.Scanning)
        {
            return;
        }

        if (!scanResult.Success)
        {
            _continuousMode = false;
            HandleScanFailure(scanResult);
            _stateMachine.TryTransition(sessionId, SessionState.Idle);
            _activeSessionId = null;
            return;
        }

        if (scanResult.Candidates.Count == 0)
        {
            _continuousMode = false;
            StatusNotificationRequested?.Invoke("KeyClick", "No interactive UIA elements found in this window.", false);
            _stateMachine.TryTransition(sessionId, SessionState.Idle);
            _activeSessionId = null;
            return;
        }

        if (NativeMethods.GetForegroundWindow() != hwnd)
        {
            _continuousMode = false;
            _stateMachine.TryTransition(sessionId, SessionState.Idle);
            _activeSessionId = null;
            return;
        }

        IReadOnlyList<CandidateDto> sorted = _sorter.Sort(scanResult.Candidates, _settings.RowSortTolerancePixels);
        HintGenerationResult generated = _hintGenerator.Generate(
            sorted,
            _settings.HintAlphabet,
            _settings.DefaultHintLength);

        _assignments = generated.Assignments;
        _hintLength = generated.HintLength;
        _targetWindowBounds = scanResult.WindowBounds;
        _lastActivityUtc = DateTime.UtcNow;

        if (!_stateMachine.TryTransition(sessionId, SessionState.ShowingHints))
        {
            await CancelSessionAsync("Invalid state transition").ConfigureAwait(true);
            return;
        }

        _overlayWindow.ShowHints(
            _targetWindowBounds,
            _assignments,
            _settings.ShowControlTypeInDebug,
            CurrentOverlayStatus);
        _inputHost.ArmSelectionHook();
        _watchdogTimer.Start();
    }

    private async Task HandleKeyActionAsync(KeyAction action)
    {
        string? sessionId = _activeSessionId;
        if (sessionId is null || !_stateMachine.IsSelectionInputActive)
        {
            return;
        }

        _lastActivityUtc = DateTime.UtcNow;

        if (action.Kind == KeyActionKind.ToggleContextMenuMode)
        {
            ToggleContextMenuMode(sessionId);
            return;
        }

        if (_pendingActionChoice is not null)
        {
            await HandleActionChoiceAsync(sessionId, action).ConfigureAwait(true);
            return;
        }

        switch (action.Kind)
        {
            case KeyActionKind.Cancel:
            case KeyActionKind.PassThroughAndCancel:
                await CancelSessionAsync("Cancelled by user").ConfigureAwait(true);
                return;

            case KeyActionKind.Backspace:
                if (_typedPrefix.Length > 0)
                {
                    _typedPrefix = _typedPrefix[..^1];
                    if (_typedPrefix.Length == 0)
                    {
                        _stateMachine.TryTransition(sessionId, SessionState.ShowingHints);
                    }
                    else
                    {
                        _stateMachine.TryTransition(sessionId, SessionState.Filtering);
                    }

                    _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
                }

                return;

            case KeyActionKind.AlphabetChar:
                string nextPrefix = _typedPrefix + char.ToUpperInvariant(action.Letter);
                _stateMachine.TryTransition(sessionId, SessionState.Filtering);

                HintMatchResult match = _hintMatcher.Match(_assignments, _hintLength, nextPrefix);
                if (match.IsInvalidPrefix)
                {
                    _typedPrefix = string.Empty;
                    _stateMachine.TryTransition(sessionId, SessionState.ShowingHints);
                    _overlayWindow.UpdatePrefix(
                        string.Empty,
                        isErrorFlash: true,
                        statusText: CurrentOverlayStatus);
                    return;
                }

                if (match.ExactMatch is not null)
                {
                    _typedPrefix = match.Prefix;
                    if (_contextMenuMode)
                    {
                        await ExecuteCandidateAsync(
                            sessionId,
                            match.ExactMatch,
                            UiaActionKind.ContextMenu).ConfigureAwait(true);
                    }
                    else if (match.ExactMatch.Candidate.AlternateActionKind is not null)
                    {
                        BeginActionChoice(sessionId, match.ExactMatch);
                    }
                    else
                    {
                        await ExecuteCandidateAsync(
                            sessionId,
                            match.ExactMatch,
                            match.ExactMatch.Candidate.ActionKind).ConfigureAwait(true);
                    }

                    return;
                }

                _typedPrefix = match.Prefix;
                _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
                return;
        }
    }

    private void ToggleContextMenuMode(string sessionId)
    {
        _contextMenuMode = !_contextMenuMode;
        _pendingActionChoice = null;
        _typedPrefix = string.Empty;

        if (_stateMachine.CurrentState is SessionState.Filtering or SessionState.ChoosingAction)
        {
            _stateMachine.TryTransition(sessionId, SessionState.ShowingHints);
        }

        _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
    }

    private void BeginActionChoice(string sessionId, HintAssignment assignment)
    {
        if (!_stateMachine.TryTransition(sessionId, SessionState.ChoosingAction))
        {
            _ = CancelSessionAsync("Action selection state invalid");
            return;
        }

        _pendingActionChoice = assignment;
        _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
    }

    private async Task HandleActionChoiceAsync(string sessionId, KeyAction action)
    {
        HintAssignment assignment = _pendingActionChoice!;
        switch (action.Kind)
        {
            case KeyActionKind.AlphabetChar when action.Letter == 'S':
                _pendingActionChoice = null;
                await ExecuteCandidateAsync(
                    sessionId,
                    assignment,
                    assignment.Candidate.ActionKind).ConfigureAwait(true);
                return;

            case KeyActionKind.AlphabetChar when action.Letter == 'O' &&
                assignment.Candidate.AlternateActionKind is UiaActionKind alternateAction:
                _pendingActionChoice = null;
                await ExecuteCandidateAsync(sessionId, assignment, alternateAction).ConfigureAwait(true);
                return;

            case KeyActionKind.Backspace:
                _pendingActionChoice = null;
                _typedPrefix = string.Empty;
                _stateMachine.TryTransition(sessionId, SessionState.ShowingHints);
                _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
                return;

            case KeyActionKind.Cancel:
            case KeyActionKind.PassThroughAndCancel:
                await CancelSessionAsync("Cancelled by user").ConfigureAwait(true);
                return;

            case KeyActionKind.AlphabetChar:
                _overlayWindow.UpdatePrefix(_typedPrefix, statusText: CurrentOverlayStatus);
                return;
        }
    }

    private async Task ExecuteCandidateAsync(
        string sessionId,
        HintAssignment assignment,
        UiaActionKind actionKind)
    {
        _watchdogTimer.Stop();
        _inputHost.DisarmSelectionHook();
        _overlayWindow.HideOverlay();

        if (!_stateMachine.TryTransition(sessionId, SessionState.Executing))
        {
            await CancelSessionAsync("Execution state invalid").ConfigureAwait(true);
            return;
        }

        ExecuteRequest request = new(
            sessionId,
            assignment.Candidate.CandidateId,
            _targetHwnd.ToInt64(),
            _targetPid,
            actionKind);

        ExecuteResult result = await _automationClient.ExecuteAsync(
            request,
            TimeSpan.FromMilliseconds(_settings.ExecuteTimeoutMilliseconds)).ConfigureAwait(true);

        if (!result.Success && result.FailureReason == ExecuteFailureReason.AccessDeniedOrUiPi)
        {
            StatusNotificationRequested?.Invoke(
                "KeyClick Privilege Restriction",
                "Cannot automate an elevated (Administrator) window while KeyClick runs as a standard user.",
                true);
        }
        else if (!result.Success && result.FailureReason == ExecuteFailureReason.Timeout)
        {
            StatusNotificationRequested?.Invoke(
                "KeyClick Timeout",
                "UIA operation timed out; worker was restarted safely without retrying.",
                true);
        }
        else if (!result.Success)
        {
            StatusNotificationRequested?.Invoke(
                actionKind == UiaActionKind.ContextMenu ? "KeyClick Context Menu Failed" : "KeyClick Action Failed",
                result.ErrorMessage ?? $"Operation failed: {result.FailureReason}.",
                true);
        }

        bool restartContinuousSelection = result.Success &&
            _continuousMode &&
            actionKind != UiaActionKind.Focus;
        if (!result.Success || actionKind == UiaActionKind.Focus)
        {
            _continuousMode = false;
        }

        _assignments = [];
        _pendingActionChoice = null;
        _typedPrefix = string.Empty;
        _contextMenuMode = false;
        _activeSessionId = null;
        _stateMachine.TryTransition(sessionId, SessionState.Idle);

        if (restartContinuousSelection && !_disposed)
        {
            await StartSessionAsync().ConfigureAwait(true);
        }
    }

    private async Task CancelSessionAsync(string reason)
    {
        _ = reason;
        _watchdogTimer.Stop();
        _inputHost.DisarmSelectionHook();
        _overlayWindow.HideOverlay();

        string? sessionId = _activeSessionId;
        _assignments = [];
        _pendingActionChoice = null;
        _typedPrefix = string.Empty;
        _continuousMode = false;
        _contextMenuMode = false;
        _activeSessionId = null;

        if (sessionId is not null)
        {
            _stateMachine.TryTransition(sessionId, SessionState.Cancelling);
            await _automationClient.ClearSessionAsync(sessionId).ConfigureAwait(true);
            _stateMachine.TryTransition(sessionId, SessionState.Idle);
        }
        else
        {
            _stateMachine.ForceReset();
        }
    }

    private void OnWatchdogTick(object? sender, EventArgs e)
    {
        if (!_stateMachine.IsSelectionInputActive)
        {
            _watchdogTimer.Stop();
            return;
        }

        if (DateTime.UtcNow - _lastActivityUtc > TimeSpan.FromSeconds(_settings.SessionIdleTimeoutSeconds))
        {
            _ = CancelSessionAsync("Idle timeout");
            return;
        }

        nint currentFg = NativeMethods.GetForegroundWindow();
        if (currentFg != _targetHwnd || !NativeMethods.IsWindow(_targetHwnd) || NativeMethods.IsIconic(_targetHwnd))
        {
            _ = CancelSessionAsync("Foreground changed");
            return;
        }

        if (TryGetWindowBounds(_targetHwnd, out ScreenRect currentBounds) && currentBounds != _targetWindowBounds)
        {
            _ = CancelSessionAsync("Window moved or resized");
        }
    }

    private void HandleScanFailure(ScanResult scanResult)
    {
        switch (scanResult.FailureReason)
        {
            case ScanFailureReason.AccessDeniedOrUiPi:
                StatusNotificationRequested?.Invoke(
                    "KeyClick Privilege Restriction",
                    "Cannot scan an elevated (Administrator) window from a standard user session.",
                    true);
                break;

            case ScanFailureReason.Timeout:
                StatusNotificationRequested?.Invoke(
                    "KeyClick Scan Timeout",
                    "The target window's UIA tree did not respond within the timeout; worker restarted.",
                    true);
                break;

            case ScanFailureReason.WorkerError:
                StatusNotificationRequested?.Invoke(
                    "KeyClick Worker Error",
                    scanResult.ErrorMessage ?? "UIA scan failed.",
                    true);
                break;
        }
    }

    private static bool IsEligibleTargetWindow(nint hwnd, out int pid, out ScreenRect bounds)
    {
        pid = 0;
        bounds = default;

        if (hwnd == 0 || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
        {
            return false;
        }

        _ = NativeMethods.GetWindowThreadProcessId(hwnd, out uint rawPid);
        pid = unchecked((int)rawPid);
        if (pid <= 0 || pid == Environment.ProcessId)
        {
            return false;
        }

        return TryGetWindowBounds(hwnd, out bounds) && bounds.IsValid;
    }

    private static bool TryGetWindowBounds(nint hwnd, out ScreenRect bounds)
    {
        int hr = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeMethods.DwmwaExtendedFrameBounds,
            out NativeMethods.RECT dwmRect,
            Marshal.SizeOf<NativeMethods.RECT>());
        if (hr == 0)
        {
            bounds = new ScreenRect(
                dwmRect.Left,
                dwmRect.Top,
                dwmRect.Right - dwmRect.Left,
                dwmRect.Bottom - dwmRect.Top);
            if (bounds.IsValid)
            {
                return true;
            }
        }

        if (NativeMethods.GetWindowRect(hwnd, out NativeMethods.RECT rect))
        {
            bounds = new ScreenRect(
                rect.Left,
                rect.Top,
                rect.Right - rect.Left,
                rect.Bottom - rect.Top);
            return bounds.IsValid;
        }

        bounds = default;
        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _watchdogTimer.Stop();
        _inputHost.HotkeyPressed -= OnHotkeyPressed;
        _inputHost.KeyActionReceived -= OnKeyActionReceived;
        _inputHost.HookErrorOccurred -= OnHookErrorOccurred;
        _overlayWindow.DpiChangedMidSession -= OnDpiChangedMidSession;
        _inputHost.DisarmSelectionHook();
        _stateMachine.ForceReset();
    }
}

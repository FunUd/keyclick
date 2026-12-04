using System.Runtime.InteropServices;
using System.Windows.Automation;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Re-validates a candidate element and executes its resolved UI Automation operation.
/// </summary>
public interface IElementExecutor
{
    ExecuteResult Execute(ExecuteRequest request);
}

/// <summary>
/// Fail-safe UIA action executor implementing spec Section 12 pre-execution verification.
/// </summary>
public sealed class ElementExecutor : IElementExecutor
{
    private readonly ElementHandleStore _handleStore;
    private readonly IWindowResolver _windowResolver;
    private readonly IActionResolver _actionResolver;

    public ElementExecutor(
        ElementHandleStore handleStore,
        IWindowResolver windowResolver,
        IActionResolver actionResolver)
    {
        _handleStore = handleStore;
        _windowResolver = windowResolver;
        _actionResolver = actionResolver;
    }

    public ExecuteResult Execute(ExecuteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_handleStore.TryGetCandidate(
                request.SessionId,
                request.CandidateId,
                out AutomationElement? element,
                out long storedHwnd,
                out int storedPid))
        {
            return new ExecuteResult(
                request.SessionId,
                request.CandidateId,
                Success: false,
                FailureReason: ExecuteFailureReason.CandidateNotFound,
                ErrorMessage: "Candidate handle not found for the active session.");
        }

        if (element is null || storedHwnd != request.ExpectedWindowHandle || storedPid != request.ExpectedProcessId)
        {
            return new ExecuteResult(
                request.SessionId,
                request.CandidateId,
                Success: false,
                FailureReason: ExecuteFailureReason.SessionMismatch,
                ErrorMessage: "Execution target metadata does not match scanned session.");
        }

        nint hwnd = (nint)request.ExpectedWindowHandle;
        if (!_windowResolver.IsWindowAlive(hwnd))
        {
            return Fail(request, ExecuteFailureReason.WindowClosed, "Target window is no longer open.");
        }

        nint foreground = _windowResolver.GetForegroundWindowHandle();
        if (foreground != hwnd)
        {
            return Fail(request, ExecuteFailureReason.ForegroundChanged, "Foreground window changed before execution.");
        }

        int currentPid = _windowResolver.GetWindowProcessId(hwnd);
        if (currentPid != request.ExpectedProcessId)
        {
            return Fail(request, ExecuteFailureReason.ProcessChanged, "Target window process ID changed.");
        }

        try
        {
            if (!element.Current.IsEnabled)
            {
                return Fail(request, ExecuteFailureReason.ElementDisabled, "Target element is disabled.");
            }

            if (element.Current.IsOffscreen || !CandidateFilter.TryExtractScreenRect(element, out _))
            {
                return Fail(request, ExecuteFailureReason.ElementNotAvailable, "Target element is no longer visible.");
            }

            UiaActionKind defaultAction = _actionResolver.Resolve(element, out _, out UiaActionKind? alternateAction);
            UiaActionKind action = request.ActionKind == UiaActionKind.None
                ? defaultAction
                : request.ActionKind;
            if (action == UiaActionKind.None ||
                (action != UiaActionKind.ContextMenu &&
                 action != defaultAction &&
                 action != alternateAction))
            {
                return Fail(request, ExecuteFailureReason.PatternUnavailable, "Supported UIA pattern is no longer available.");
            }

            ExecuteAction(element, action);
            _handleStore.ClearSession(request.SessionId);

            return new ExecuteResult(
                request.SessionId,
                request.CandidateId,
                Success: true,
                ExecutedAction: action);
        }
        catch (ElementNotAvailableException ex)
        {
            return Fail(request, ExecuteFailureReason.ElementNotAvailable, ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(request, ExecuteFailureReason.AccessDeniedOrUiPi, ex.Message);
        }
        catch (COMException ex) when (unchecked((uint)ex.HResult) == 0x80070005)
        {
            return Fail(request, ExecuteFailureReason.AccessDeniedOrUiPi, ex.Message);
        }
        catch (Exception ex)
        {
            return Fail(request, ExecuteFailureReason.ExecutionFailed, ex.Message);
        }
    }

    private static void ExecuteAction(AutomationElement element, UiaActionKind action)
    {
        switch (action)
        {
            case UiaActionKind.Invoke:
                if (element.TryGetCurrentPattern(InvokePattern.Pattern, out object? inv) && inv is InvokePattern invokePattern)
                {
                    invokePattern.Invoke();
                    return;
                }

                throw new InvalidOperationException("InvokePattern unavailable at execution time.");

            case UiaActionKind.Toggle:
                if (element.TryGetCurrentPattern(TogglePattern.Pattern, out object? tog) && tog is TogglePattern togglePattern)
                {
                    togglePattern.Toggle();
                    return;
                }

                throw new InvalidOperationException("TogglePattern unavailable at execution time.");

            case UiaActionKind.Select:
                if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object? sel) && sel is SelectionItemPattern selectionPattern)
                {
                    selectionPattern.Select();
                    return;
                }

                throw new InvalidOperationException("SelectionItemPattern unavailable at execution time.");

            case UiaActionKind.Expand:
                if (element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out object? exp) && exp is ExpandCollapsePattern expandPattern)
                {
                    if (expandPattern.Current.ExpandCollapseState == ExpandCollapseState.Collapsed)
                    {
                        expandPattern.Expand();
                    }
                    else
                    {
                        expandPattern.Collapse();
                    }

                    return;
                }

                throw new InvalidOperationException("ExpandCollapsePattern unavailable at execution time.");

            case UiaActionKind.Focus:
                element.SetFocus();
                return;

            case UiaActionKind.ContextMenu:
                RightClickInvoker.Invoke(element);
                return;

            default:
                throw new NotSupportedException($"Unsupported UIA action kind: {action}.");
        }
    }

    private static ExecuteResult Fail(ExecuteRequest request, ExecuteFailureReason reason, string message) =>
        new(request.SessionId, request.CandidateId, Success: false, FailureReason: reason, ErrorMessage: message);
}

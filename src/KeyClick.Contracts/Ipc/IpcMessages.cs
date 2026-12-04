using KeyClick.Contracts.Models;

namespace KeyClick.Contracts.Ipc;

/// <summary>
/// Request sent from KeyClick.App to KeyClick.AutomationHost to scan the target foreground window.
/// </summary>
public sealed record ScanRequest(
    string SessionId,
    long WindowHandle,
    int ProcessId,
    int MaxDepth,
    int MaxVisitedNodes,
    int MaxCandidates);

/// <summary>
/// Result of a UIA tree scan for a single foreground window.
/// </summary>
public sealed record ScanResult(
    string SessionId,
    bool Success,
    ScreenRect WindowBounds,
    IReadOnlyList<CandidateDto> Candidates,
    int VisitedNodeCount,
    bool TruncatedByLimit,
    ScanFailureReason FailureReason = ScanFailureReason.None,
    string? ErrorMessage = null,
    long ChildEnumerationMilliseconds = 0,
    long CandidateEvaluationMilliseconds = 0);

/// <summary>
/// Request sent from KeyClick.App to KeyClick.AutomationHost to execute a selected candidate.
/// </summary>
public sealed record ExecuteRequest(
    string SessionId,
    int CandidateId,
    long ExpectedWindowHandle,
    int ExpectedProcessId,
    UiaActionKind ActionKind = UiaActionKind.None);

/// <summary>
/// Outcome of executing a UIA action on a previously scanned candidate.
/// </summary>
public sealed record ExecuteResult(
    string SessionId,
    int CandidateId,
    bool Success,
    UiaActionKind ExecutedAction = UiaActionKind.None,
    ExecuteFailureReason FailureReason = ExecuteFailureReason.None,
    string? ErrorMessage = null);

/// <summary>
/// Instructs KeyClick.AutomationHost to release all AutomationElement references for a session.
/// </summary>
public sealed record ClearSessionRequest(string SessionId);

/// <summary>
/// Health check request for worker liveness verification.
/// </summary>
public sealed record PingRequest(long TimestampUtcTicks);

/// <summary>
/// Health check response from the worker.
/// </summary>
public sealed record PongResponse(long TimestampUtcTicks, int WorkerProcessId);

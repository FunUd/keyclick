namespace KeyClick.Contracts.Models;

/// <summary>
/// Categorized reasons why a UIA window scan failed or aborted.
/// </summary>
public enum ScanFailureReason
{
    None = 0,
    InvalidWindow = 1,
    WindowClosed = 2,
    AccessDeniedOrUiPi = 3,
    Timeout = 4,
    WorkerError = 5,
    TooManyCandidates = 6
}

/// <summary>
/// Categorized reasons why executing a candidate's UIA action failed safely.
/// </summary>
public enum ExecuteFailureReason
{
    None = 0,
    SessionMismatch = 1,
    CandidateNotFound = 2,
    WindowClosed = 3,
    ForegroundChanged = 4,
    ProcessChanged = 5,
    ElementNotAvailable = 6,
    ElementDisabled = 7,
    PatternUnavailable = 8,
    AccessDeniedOrUiPi = 9,
    Timeout = 10,
    ExecutionFailed = 11
}

namespace KeyClick.Core.Session;

/// <summary>
/// States in a KeyClick selection session lifecycle (see spec Section 13).
/// </summary>
public enum SessionState
{
    Idle = 0,
    Capturing = 1,
    Scanning = 2,
    ShowingHints = 3,
    Filtering = 4,
    Executing = 5,
    Cancelling = 6,
    ChoosingAction = 7
}

/// <summary>
/// Enforces valid session state transitions and re-entrancy guards in a thread-safe manner.
/// </summary>
public sealed class SessionStateMachine
{
    private readonly Lock _gate = new();
    private SessionState _state = SessionState.Idle;
    private string? _activeSessionId;

    public SessionState CurrentState
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public string? ActiveSessionId
    {
        get
        {
            lock (_gate)
            {
                return _activeSessionId;
            }
        }
    }

    public bool IsSelectionInputActive
    {
        get
        {
            lock (_gate)
            {
                return _state is SessionState.ShowingHints or SessionState.Filtering or SessionState.ChoosingAction;
            }
        }
    }

    /// <summary>
    /// Attempts to begin a new session from <see cref="SessionState.Idle"/>.
    /// </summary>
    public bool TryBeginSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        lock (_gate)
        {
            if (_state != SessionState.Idle)
            {
                return false;
            }

            _state = SessionState.Capturing;
            _activeSessionId = sessionId;
            return true;
        }
    }

    /// <summary>
    /// Attempts to transition to <paramref name="next"/> for the specified <paramref name="sessionId"/>.
    /// </summary>
    public bool TryTransition(string sessionId, SessionState next)
    {
        lock (_gate)
        {
            if (!string.Equals(_activeSessionId, sessionId, StringComparison.Ordinal))
            {
                return false;
            }

            if (!IsValidTransition(_state, next))
            {
                return false;
            }

            _state = next;
            if (next == SessionState.Idle)
            {
                _activeSessionId = null;
            }

            return true;
        }
    }

    /// <summary>
    /// Forces reset to <see cref="SessionState.Idle"/> during error recovery or shutdown.
    /// </summary>
    public void ForceReset()
    {
        lock (_gate)
        {
            _state = SessionState.Idle;
            _activeSessionId = null;
        }
    }

    private static bool IsValidTransition(SessionState current, SessionState next) =>
        (current, next) switch
        {
            (SessionState.Capturing, SessionState.Scanning) => true,
            (SessionState.Capturing, SessionState.Cancelling) => true,
            (SessionState.Capturing, SessionState.Idle) => true,

            (SessionState.Scanning, SessionState.ShowingHints) => true,
            (SessionState.Scanning, SessionState.Cancelling) => true,
            (SessionState.Scanning, SessionState.Idle) => true,

            (SessionState.ShowingHints, SessionState.Filtering) => true,
            (SessionState.ShowingHints, SessionState.Cancelling) => true,

            (SessionState.Filtering, SessionState.Filtering) => true,
            (SessionState.Filtering, SessionState.ShowingHints) => true,
            (SessionState.Filtering, SessionState.ChoosingAction) => true,
            (SessionState.Filtering, SessionState.Executing) => true,
            (SessionState.Filtering, SessionState.Cancelling) => true,

            (SessionState.ChoosingAction, SessionState.ShowingHints) => true,
            (SessionState.ChoosingAction, SessionState.Executing) => true,
            (SessionState.ChoosingAction, SessionState.Cancelling) => true,

            (SessionState.Executing, SessionState.Idle) => true,
            (SessionState.Executing, SessionState.Cancelling) => true,

            (SessionState.Cancelling, SessionState.Idle) => true,

            _ => false
        };
}

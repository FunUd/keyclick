using System.Collections.Concurrent;
using System.Windows.Automation;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Holds live <see cref="AutomationElement"/> handles for the current active session only.
/// </summary>
public sealed class ElementHandleStore
{
    private readonly Lock _gate = new();
    private string? _activeSessionId;
    private long _targetHwnd;
    private int _targetProcessId;
    private Dictionary<int, AutomationElement> _elements = [];

    public void ReplaceSession(
        string sessionId,
        long targetHwnd,
        int targetProcessId,
        Dictionary<int, AutomationElement> elements)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(elements);

        lock (_gate)
        {
            _activeSessionId = sessionId;
            _targetHwnd = targetHwnd;
            _targetProcessId = targetProcessId;
            _elements = elements;
        }
    }

    public bool TryGetCandidate(
        string sessionId,
        int candidateId,
        out AutomationElement? element,
        out long targetHwnd,
        out int targetProcessId)
    {
        lock (_gate)
        {
            if (!string.Equals(_activeSessionId, sessionId, StringComparison.Ordinal))
            {
                element = null;
                targetHwnd = 0;
                targetProcessId = 0;
                return false;
            }

            targetHwnd = _targetHwnd;
            targetProcessId = _targetProcessId;
            return _elements.TryGetValue(candidateId, out element);
        }
    }

    public void ClearSession(string? sessionId = null)
    {
        lock (_gate)
        {
            if (sessionId is null || string.Equals(_activeSessionId, sessionId, StringComparison.Ordinal))
            {
                _activeSessionId = null;
                _targetHwnd = 0;
                _targetProcessId = 0;
                _elements.Clear();
            }
        }
    }
}

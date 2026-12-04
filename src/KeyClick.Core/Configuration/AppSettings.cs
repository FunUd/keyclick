namespace KeyClick.Core.Configuration;

/// <summary>
/// Persistent user configuration for KeyClick.
/// </summary>
public sealed record AppSettings
{
    public const string DefaultHotkey = "Ctrl+Shift+Space";
    public const string DefaultContextMenuModeKey = "Tab";
    public const string DefaultHintAlphabet = "ASDFGHJKLQWERTYUIOPZXCVBNM";
    public const int DefaultMinHintLength = 2;
    public const int DefaultMaxCandidatesLimit = 5000;
    public const int DefaultMaxTraversalDepth = 64;
    public const int DefaultMaxVisitedNodes = 10000;
    public const int DefaultScanTimeoutMs = 8000;
    public const int DefaultExecuteTimeoutMs = 3000;
    public const int DefaultSessionIdleTimeoutSec = 15;
    public const double DefaultRowSortTolerancePx = 12.0;

    public string Hotkey { get; init; } = DefaultHotkey;
    public string ContextMenuModeKey { get; init; } = DefaultContextMenuModeKey;
    public string HintAlphabet { get; init; } = DefaultHintAlphabet;
    public int DefaultHintLength { get; init; } = DefaultMinHintLength;
    public int MaxCandidates { get; init; } = DefaultMaxCandidatesLimit;
    public int MaxTraversalDepth { get; init; } = DefaultMaxTraversalDepth;
    public int MaxVisitedNodes { get; init; } = DefaultMaxVisitedNodes;
    public int ScanTimeoutMilliseconds { get; init; } = DefaultScanTimeoutMs;
    public int ExecuteTimeoutMilliseconds { get; init; } = DefaultExecuteTimeoutMs;
    public int SessionIdleTimeoutSeconds { get; init; } = DefaultSessionIdleTimeoutSec;
    public double RowSortTolerancePixels { get; init; } = DefaultRowSortTolerancePx;
    public bool ShowControlTypeInDebug { get; init; }
    public bool StartWithWindows { get; init; }
}

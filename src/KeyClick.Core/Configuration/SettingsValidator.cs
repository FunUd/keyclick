using KeyClick.Core.Input;

namespace KeyClick.Core.Configuration;

/// <summary>
/// Normalizes and validates <see cref="AppSettings"/>, reverting invalid fields to safe defaults.
/// </summary>
public static class SettingsValidator
{
    public const int AbsoluteMaxCandidates = 17576; // 26^3

    /// <summary>
    /// Validates <paramref name="settings"/> and returns a sanitized copy along with any correction warnings.
    /// </summary>
    public static (AppSettings Sanitized, IReadOnlyList<string> Warnings) ValidateAndNormalize(AppSettings? settings)
    {
        if (settings is null)
        {
            return (new AppSettings(), ["Settings object was null; restored defaults."]);
        }

        List<string> warnings = [];

        string hotkey = settings.Hotkey;
        if (!HotkeyGesture.TryParse(hotkey, out HotkeyGesture parsedGesture))
        {
            warnings.Add($"Invalid Hotkey '{settings.Hotkey}'; restored '{AppSettings.DefaultHotkey}'.");
            hotkey = AppSettings.DefaultHotkey;
        }
        else
        {
            hotkey = parsedGesture.ToString();
        }

        string contextMenuModeKey = settings.ContextMenuModeKey;
        if (!KeyInputParser.TryGetContextMenuModeVirtualKey(contextMenuModeKey, out _))
        {
            warnings.Add($"Invalid ContextMenuModeKey '{settings.ContextMenuModeKey}'; restored '{AppSettings.DefaultContextMenuModeKey}'.");
            contextMenuModeKey = AppSettings.DefaultContextMenuModeKey;
        }
        else
        {
            contextMenuModeKey = contextMenuModeKey.Trim().ToUpperInvariant() == "TAB"
                ? "Tab"
                : contextMenuModeKey.Trim().ToUpperInvariant();
        }

        string alphabet = NormalizeAlphabet(settings.HintAlphabet, out bool alphabetValid);
        if (!alphabetValid)
        {
            warnings.Add("Invalid HintAlphabet (must contain all 26 unique A-Z letters); restored default.");
        }

        int defaultHintLength = settings.DefaultHintLength;
        if (defaultHintLength is < 2 or > 3)
        {
            warnings.Add($"DefaultHintLength {settings.DefaultHintLength} out of range [2..3]; restored {AppSettings.DefaultMinHintLength}.");
            defaultHintLength = AppSettings.DefaultMinHintLength;
        }

        int maxCandidates = settings.MaxCandidates;
        if (maxCandidates < 1 || maxCandidates > AbsoluteMaxCandidates)
        {
            warnings.Add($"MaxCandidates {settings.MaxCandidates} out of range [1..{AbsoluteMaxCandidates}]; restored {AppSettings.DefaultMaxCandidatesLimit}.");
            maxCandidates = AppSettings.DefaultMaxCandidatesLimit;
        }

        int maxDepth = settings.MaxTraversalDepth;
        if (maxDepth is < 8 or > 256)
        {
            warnings.Add($"MaxTraversalDepth {settings.MaxTraversalDepth} out of range [8..256]; restored {AppSettings.DefaultMaxTraversalDepth}.");
            maxDepth = AppSettings.DefaultMaxTraversalDepth;
        }

        int maxVisitedNodes = settings.MaxVisitedNodes;
        if (maxVisitedNodes is < 100 or > 100000)
        {
            warnings.Add($"MaxVisitedNodes {settings.MaxVisitedNodes} out of range [100..100000]; restored {AppSettings.DefaultMaxVisitedNodes}.");
            maxVisitedNodes = AppSettings.DefaultMaxVisitedNodes;
        }

        int scanTimeout = settings.ScanTimeoutMilliseconds;
        if (scanTimeout is < 500 or > 30000)
        {
            warnings.Add($"ScanTimeoutMilliseconds {settings.ScanTimeoutMilliseconds} out of range [500..30000]; restored {AppSettings.DefaultScanTimeoutMs}.");
            scanTimeout = AppSettings.DefaultScanTimeoutMs;
        }

        int executeTimeout = settings.ExecuteTimeoutMilliseconds;
        if (executeTimeout is < 500 or > 30000)
        {
            warnings.Add($"ExecuteTimeoutMilliseconds {settings.ExecuteTimeoutMilliseconds} out of range [500..30000]; restored {AppSettings.DefaultExecuteTimeoutMs}.");
            executeTimeout = AppSettings.DefaultExecuteTimeoutMs;
        }

        int idleTimeout = settings.SessionIdleTimeoutSeconds;
        if (idleTimeout is < 3 or > 300)
        {
            warnings.Add($"SessionIdleTimeoutSeconds {settings.SessionIdleTimeoutSeconds} out of range [3..300]; restored {AppSettings.DefaultSessionIdleTimeoutSec}.");
            idleTimeout = AppSettings.DefaultSessionIdleTimeoutSec;
        }

        double rowTolerance = settings.RowSortTolerancePixels;
        if (!double.IsFinite(rowTolerance) || rowTolerance is < 0 or > 64)
        {
            warnings.Add($"RowSortTolerancePixels {settings.RowSortTolerancePixels} out of range [0..64]; restored {AppSettings.DefaultRowSortTolerancePx}.");
            rowTolerance = AppSettings.DefaultRowSortTolerancePx;
        }

        AppSettings sanitized = settings with
        {
            Hotkey = hotkey,
            ContextMenuModeKey = contextMenuModeKey,
            HintAlphabet = alphabet,
            DefaultHintLength = defaultHintLength,
            MaxCandidates = maxCandidates,
            MaxTraversalDepth = maxDepth,
            MaxVisitedNodes = maxVisitedNodes,
            ScanTimeoutMilliseconds = scanTimeout,
            ExecuteTimeoutMilliseconds = executeTimeout,
            SessionIdleTimeoutSeconds = idleTimeout,
            RowSortTolerancePixels = rowTolerance
        };

        return (sanitized, warnings);
    }

    private static string NormalizeAlphabet(string? raw, out bool valid)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            valid = false;
            return AppSettings.DefaultHintAlphabet;
        }

        string upper = raw.Trim().ToUpperInvariant();
        if (upper.Length != 26)
        {
            valid = false;
            return AppSettings.DefaultHintAlphabet;
        }

        HashSet<char> seen = new(26);
        foreach (char c in upper)
        {
            if (c is < 'A' or > 'Z' || !seen.Add(c))
            {
                valid = false;
                return AppSettings.DefaultHintAlphabet;
            }
        }

        valid = true;
        return upper;
    }
}

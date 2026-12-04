using System.Globalization;
using System.IO;
using System.Text;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;

namespace KeyClick.App.Diagnostics;

internal static class ScanDiagnosticsLog
{
    private const int SlowScanThresholdMilliseconds = 500;
    private const long MaxLogSizeBytes = 512 * 1024;
#if DEBUG
    private const string BuildConfiguration = "Debug";
#else
    private const string BuildConfiguration = "Release";
#endif
    private static readonly object SyncRoot = new();

    public static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KeyClick",
        "scan-diagnostics.log");

    public static bool TryWrite(ScanResult result, long elapsedMilliseconds, out string? error)
    {
        error = null;
        if (result.Success && elapsedMilliseconds < SlowScanThresholdMilliseconds)
        {
            return true;
        }

        string visitedNodes = result.FailureReason == ScanFailureReason.Timeout
            ? "unavailable"
            : result.VisitedNodeCount.ToString(CultureInfo.InvariantCulture);
        string line = string.Join(
            " ",
            DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            $"build={BuildConfiguration}",
            $"elapsedMs={elapsedMilliseconds.ToString(CultureInfo.InvariantCulture)}",
            $"result={(result.Success ? "success" : result.FailureReason.ToString())}",
            $"visitedNodes={visitedNodes}",
            $"candidates={result.Candidates.Count.ToString(CultureInfo.InvariantCulture)}",
            $"truncated={result.TruncatedByLimit.ToString().ToLowerInvariant()}",
            $"childrenMs={result.ChildEnumerationMilliseconds.ToString(CultureInfo.InvariantCulture)}",
            $"evaluationMs={result.CandidateEvaluationMilliseconds.ToString(CultureInfo.InvariantCulture)}");

        try
        {
            lock (SyncRoot)
            {
                string? directory = Path.GetDirectoryName(LogFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (File.Exists(LogFilePath) && new FileInfo(LogFilePath).Length >= MaxLogSizeBytes)
                {
                    File.WriteAllText(LogFilePath, string.Empty);
                }

                File.AppendAllText(LogFilePath, line + Environment.NewLine, Encoding.UTF8);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            error = $"Could not write scan diagnostics ({ex.GetType().Name}).";
            return false;
        }
    }
}

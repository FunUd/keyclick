using System.Diagnostics;
using KeyClick.AutomationHost.Ipc;
using KeyClick.AutomationHost.Uia;

namespace KeyClick.AutomationHost;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (!TryParseArgs(args, out string pipeName, out int? parentPid))
        {
            return 2;
        }

        using CancellationTokenSource cts = new();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        Task? parentWatchTask = parentPid.HasValue
            ? WatchParentProcessAsync(parentPid.Value, cts)
            : null;

        WindowResolver windowResolver = new();
        ActionResolver actionResolver = new();
        CandidateFilter candidateFilter = new();
        ElementScanner scanner = new(actionResolver, candidateFilter);
        ElementHandleStore handleStore = new();
        ElementExecutor executor = new(handleStore, windowResolver, actionResolver);

        using UiaWorker worker = new(windowResolver, scanner, executor, handleStore);
        PipeServer server = new(pipeName, worker);

        try
        {
            await server.RunAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Clean shutdown.
        }

        cts.Cancel();
        if (parentWatchTask is not null)
        {
            await parentWatchTask.ConfigureAwait(false);
        }

        return 0;
    }

    private static bool TryParseArgs(string[] args, out string pipeName, out int? parentPid)
    {
        pipeName = "keyclick-uia-default";
        parentPid = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--pipe", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                pipeName = args[++i];
            }
            else if (string.Equals(args[i], "--parent-pid", StringComparison.OrdinalIgnoreCase) &&
                     i + 1 < args.Length &&
                     int.TryParse(args[++i], out int pid) &&
                     pid > 0)
            {
                parentPid = pid;
            }
        }

        return !string.IsNullOrWhiteSpace(pipeName);
    }

    private static async Task WatchParentProcessAsync(int parentPid, CancellationTokenSource cts)
    {
        try
        {
            using Process parent = Process.GetProcessById(parentPid);
            await parent.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch
        {
            // Parent already exited or cannot be inspected.
        }
        finally
        {
            cts.Cancel();
        }
    }
}

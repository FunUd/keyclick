using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using KeyClick.App.Ipc;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.IntegrationTests;

[TestClass]
public sealed partial class UiaIntegrationTests
{
    private const int SwRestore = 9;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hWnd);

    [TestMethod]
    public async Task AutomationHost_ScansTestHarnessControls_AndRecoversAfterWorkerKill()
    {
        string harnessPath = Path.Combine(AppContext.BaseDirectory, "KeyClick.TestHarness.exe");
        string workerPath = Path.Combine(AppContext.BaseDirectory, "KeyClick.AutomationHost.exe");

        Assert.IsTrue(File.Exists(harnessPath), $"TestHarness missing at {harnessPath}");
        Assert.IsTrue(File.Exists(workerPath), $"AutomationHost missing at {workerPath}");

        using Process harness = Process.Start(new ProcessStartInfo(harnessPath) { UseShellExecute = false })!;
        try
        {
            nint hwnd = await WaitForMainWindowAsync(harness, TimeSpan.FromSeconds(10));
            Assert.AreNotEqual(0, hwnd, "TestHarness window handle was not created.");

            // Allow WPF layout/UIA tree to settle.
            await Task.Delay(500);

            using NamedPipeAutomationClient client = new(workerPath);

            // 1. Scan TestHarness window via Named Pipe IPC
            string session1 = Guid.NewGuid().ToString("N");
            ScanResult scan1 = await client.ScanAsync(
                new ScanRequest(session1, hwnd.ToInt64(), harness.Id, 64, 10000, 5000),
                TimeSpan.FromSeconds(5));

            Assert.IsTrue(scan1.Success, $"Scan failed: {scan1.FailureReason} - {scan1.ErrorMessage}");
            Assert.IsTrue(scan1.WindowBounds.IsValid);
            Assert.IsTrue(scan1.Candidates.Count >= 10, $"Expected >=10 controls, got {scan1.Candidates.Count}");

            HashSet<string> controlTypes = scan1.Candidates.Select(c => c.ControlTypeName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.IsTrue(controlTypes.Contains("Button"), "Button not detected.");
            Assert.IsTrue(controlTypes.Contains("Hyperlink"), "Hyperlink not detected.");
            Assert.IsTrue(controlTypes.Contains("CheckBox"), "CheckBox not detected.");
            Assert.IsTrue(controlTypes.Contains("RadioButton"), "RadioButton not detected.");
            Assert.IsTrue(
                controlTypes.Contains("ComboBox"),
                $"ComboBox not detected. Found: {string.Join(", ", controlTypes.OrderBy(type => type, StringComparer.OrdinalIgnoreCase))}");
            Assert.IsTrue(controlTypes.Contains("TabItem"), "TabItem not detected.");
            Assert.IsTrue(controlTypes.Contains("ListItem"), "ListItem not detected.");
            Assert.IsTrue(controlTypes.Contains("TreeItem"), "TreeItem not detected.");
            Assert.IsTrue(controlTypes.Contains("Edit"), "Edit not detected.");
            Assert.IsTrue(controlTypes.Contains("Slider"), "Slider not detected.");

            // 2. Kill worker abruptly and verify client respawns cleanly on next scan
            client.KillWorker();

            string session2 = Guid.NewGuid().ToString("N");
            ScanResult scan2 = await client.ScanAsync(
                new ScanRequest(session2, hwnd.ToInt64(), harness.Id, 64, 10000, 5000),
                TimeSpan.FromSeconds(5));

            Assert.IsTrue(scan2.Success, $"Rescan after worker kill failed: {scan2.ErrorMessage}");
            CollectionAssert.AreEqual(
                scan1.Candidates.ToArray(),
                scan2.Candidates.ToArray(),
                "Candidate order and metadata changed after the worker restarted.");

            // 3. Test semantic execution when harness window can be brought to foreground
            if (await BringWindowToForegroundAsync(hwnd, TimeSpan.FromSeconds(2)))
            {
                CandidateDto button = scan2.Candidates.First(c => c.ControlTypeName == "Button" && c.ActionKind == UiaActionKind.Invoke);
                ExecuteResult invokeRes = await client.ExecuteAsync(
                    new ExecuteRequest(session2, button.CandidateId, hwnd.ToInt64(), harness.Id),
                    TimeSpan.FromSeconds(5));
                Assert.IsTrue(invokeRes.Success, $"Button invoke failed: {invokeRes.FailureReason} - {invokeRes.ErrorMessage}");
                Assert.AreEqual(UiaActionKind.Invoke, invokeRes.ExecutedAction);

                // Verify TextBox focus & Toggle CheckBox on fresh session
                Assert.IsTrue(
                    await BringWindowToForegroundAsync(hwnd, TimeSpan.FromSeconds(2)),
                    "TestHarness window could not be restored after invoking the button.");

                string session3 = Guid.NewGuid().ToString("N");
                ScanResult scan3 = await client.ScanAsync(
                    new ScanRequest(session3, hwnd.ToInt64(), harness.Id, 64, 10000, 5000),
                    TimeSpan.FromSeconds(5));
                Assert.IsTrue(scan3.Success, $"Rescan before toggle failed: {scan3.FailureReason} - {scan3.ErrorMessage}");

                CandidateDto checkBox = scan3.Candidates.First(c => c.ControlTypeName == "CheckBox" && c.ActionKind == UiaActionKind.Toggle);
                Assert.IsTrue(
                    await BringWindowToForegroundAsync(hwnd, TimeSpan.FromSeconds(2)),
                    "TestHarness window could not be restored before toggling the check box.");

                ExecuteResult toggleRes = await client.ExecuteAsync(
                    new ExecuteRequest(session3, checkBox.CandidateId, hwnd.ToInt64(), harness.Id),
                    TimeSpan.FromSeconds(5));
                Assert.IsTrue(toggleRes.Success, $"CheckBox toggle failed: {toggleRes.FailureReason} - {toggleRes.ErrorMessage}");

                Assert.IsTrue(
                    await BringWindowToForegroundAsync(hwnd, TimeSpan.FromSeconds(2)),
                    "TestHarness window could not be restored before opening a context menu.");

                string session4 = Guid.NewGuid().ToString("N");
                ScanResult scan4 = await client.ScanAsync(
                    new ScanRequest(session4, hwnd.ToInt64(), harness.Id, 64, 10000, 5000),
                    TimeSpan.FromSeconds(5));
                Assert.IsTrue(scan4.Success, $"Rescan before context menu failed: {scan4.ErrorMessage}");

                AutomationElement listItemElement = AutomationElement
                    .FromHandle(hwnd)
                    .FindFirst(
                        TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.AutomationIdProperty, "HarnessListItemOne"))
                    ?? throw new AssertFailedException("Test list item was not found through UI Automation.");
                System.Windows.Rect listItemBounds = listItemElement.Current.BoundingRectangle;
                CandidateDto listItemCandidate = scan4.Candidates
                    .Where(candidate => candidate.ControlTypeName == "ListItem")
                    .OrderBy(candidate =>
                        Math.Abs(candidate.Bounds.Left - listItemBounds.Left) +
                        Math.Abs(candidate.Bounds.Top - listItemBounds.Top))
                    .First();

                ExecuteResult contextMenuResult = await client.ExecuteAsync(
                    new ExecuteRequest(
                        session4,
                        listItemCandidate.CandidateId,
                        hwnd.ToInt64(),
                        harness.Id,
                        UiaActionKind.ContextMenu),
                    TimeSpan.FromSeconds(5));
                Assert.IsTrue(
                    contextMenuResult.Success,
                    $"Context menu invocation failed: {contextMenuResult.FailureReason} - {contextMenuResult.ErrorMessage}");
                Assert.AreEqual(UiaActionKind.ContextMenu, contextMenuResult.ExecutedAction);
                Assert.IsTrue(
                    await WaitForStatusTextAsync(hwnd, "ContextMenuOpened", TimeSpan.FromSeconds(2)),
                    "The list item's context menu did not open.");
            }

            // 4. Verify invalid window handle fails safely
            ScanResult invalidRes = await client.ScanAsync(
                new ScanRequest("invalid-sess", 0xDEAD, 999999, 64, 10000, 5000),
                TimeSpan.FromSeconds(5));
            Assert.IsFalse(invalidRes.Success);
            Assert.AreEqual(ScanFailureReason.InvalidWindow, invalidRes.FailureReason);
        }
        finally
        {
            if (!harness.HasExited)
            {
                harness.Kill(entireProcessTree: true);
                harness.WaitForExit(2000);
            }
        }
    }

    private static async Task<bool> BringWindowToForegroundAsync(nint hwnd, TimeSpan timeout)
    {
        _ = ShowWindow(hwnd, SwRestore);
        _ = SetForegroundWindow(hwnd);

        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetForegroundWindow() == hwnd)
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
    }

    private static async Task<nint> WaitForMainWindowAsync(Process process, TimeSpan timeout)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout && !process.HasExited)
        {
            process.Refresh();
            if (process.MainWindowHandle != 0)
            {
                return process.MainWindowHandle;
            }

            await Task.Delay(100);
        }

        return 0;
    }

    private static async Task<bool> WaitForStatusTextAsync(nint hwnd, string expectedText, TimeSpan timeout)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            AutomationElement? status = AutomationElement
                .FromHandle(hwnd)
                .FindFirst(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "HarnessStatusText"));
            if (status?.Current.Name == expectedText)
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
    }
}

using System.IO;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class MessageProtocolTests
{
    [TestMethod]
    public async Task WriteAndReadEnvelope_RoundTripsScanResult()
    {
        ScanResult expected = new(
            "sess-1",
            Success: true,
            WindowBounds: new ScreenRect(-100, 50, 1200, 800),
            Candidates:
            [
                new CandidateDto(
                    1,
                    new ScreenRect(-80, 70, 100, 30),
                    "ListItem",
                    UiaActionKind.Select,
                    UiaActionKind.Invoke)
            ],
            VisitedNodeCount: 42,
            TruncatedByLimit: false);

        IpcEnvelope env = MessageProtocol.CreateEnvelope("req-1", IpcMessageKind.ScanResult, expected);

        using MemoryStream ms = new();
        await MessageProtocol.WriteEnvelopeAsync(ms, env);
        ms.Position = 0;

        IpcEnvelope? actualEnv = await MessageProtocol.ReadEnvelopeAsync(ms);
        Assert.IsNotNull(actualEnv);
        Assert.AreEqual("req-1", actualEnv.RequestId);
        Assert.AreEqual(IpcMessageKind.ScanResult, actualEnv.Kind);

        ScanResult actual = MessageProtocol.DeserializePayload<ScanResult>(actualEnv);
        Assert.AreEqual(expected.SessionId, actual.SessionId);
        Assert.AreEqual(expected.WindowBounds, actual.WindowBounds);
        Assert.AreEqual(1, actual.Candidates.Count);
        Assert.AreEqual(UiaActionKind.Select, actual.Candidates[0].ActionKind);
        Assert.AreEqual(UiaActionKind.Invoke, actual.Candidates[0].AlternateActionKind);

        ExecuteRequest executeRequest = new("sess-1", 1, 123, 456, UiaActionKind.ContextMenu);
        IpcEnvelope executeEnvelope = MessageProtocol.CreateEnvelope("req-2", IpcMessageKind.ExecuteRequest, executeRequest);
        ExecuteRequest actualRequest = MessageProtocol.DeserializePayload<ExecuteRequest>(executeEnvelope);
        Assert.AreEqual(UiaActionKind.ContextMenu, actualRequest.ActionKind);
    }

    [TestMethod]
    public async Task ReadEnvelope_ReturnsNullOnCleanEof()
    {
        using MemoryStream empty = new();
        IpcEnvelope? result = await MessageProtocol.ReadEnvelopeAsync(empty);
        Assert.IsNull(result);
    }
}

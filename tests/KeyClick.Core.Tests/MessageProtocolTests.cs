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
            Candidates: [new CandidateDto(1, new ScreenRect(-80, 70, 100, 30), "Button", UiaActionKind.Invoke)],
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
        Assert.AreEqual(UiaActionKind.Invoke, actual.Candidates[0].ActionKind);
    }

    [TestMethod]
    public async Task ReadEnvelope_ReturnsNullOnCleanEof()
    {
        using MemoryStream empty = new();
        IpcEnvelope? result = await MessageProtocol.ReadEnvelopeAsync(empty);
        Assert.IsNull(result);
    }
}

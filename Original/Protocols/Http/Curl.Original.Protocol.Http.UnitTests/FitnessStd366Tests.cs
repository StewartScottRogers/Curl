using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Fitness finding STD-366 (BL-6552): under <c>-Z</c> a request whose reused connection died is
/// sent again on whatever connection the pool gives next, which may be another idle one that
/// died too; curl keeps sending it again up to <c>CONN_MAX_RETRIES</c> (5) times.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ResendLandsOnAnotherDeadReusedConnection_SendsTheRequestAgainUntilAConnectionAnswers()
    {
        ScriptedConnection answering = Connection(KeepAliveResponse, 65536, ReuseRequest);
        QueueConnector connector = new(
            ConnectResult.Connected(Connection(string.Empty, 65536), null, isReused: true, connectionNumber: 0),
            ConnectResult.Connected(Connection(string.Empty, 65536), null, isReused: true, connectionNumber: 1),
            ConnectResult.Connected(Connection(string.Empty, 65536), null, isReused: true, connectionNumber: 2),
            ConnectResult.Connected(answering, null, isReused: true, connectionNumber: 3));
        RecordingTransferEvents events = new();
        Diagnostics.Arrange("url, dead reused connections before the answering one", $"{ReuseUrl}, 3");

        TransferResult result = await Handler(connector).ExecuteAsync(ReuseContext(events));

        WriteResult(result);
        WriteEvents("info lines", events.Info);
        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("connect targets", 4, connector.Targets.Count);
        Assert.AreEqual(4, connector.Targets.Count);
        CollectionAssert.Contains(events.Info, "Connection died, retrying a fresh connect (retry count: 2)");
        CollectionAssert.Contains(events.Info, "Connection died, retrying a fresh connect (retry count: 3)");
    }

    [TestMethod]
    public async Task ExecuteAsync_EveryConnectionIsReusedAndDead_GivesUpAfterFiveResends()
    {
        ConnectResult[] dead = Enumerable.Range(0, 8)
            .Select(number => ConnectResult.Connected(Connection(string.Empty, 65536), null, isReused: true, connectionNumber: number))
            .ToArray();
        QueueConnector connector = new(dead);
        Diagnostics.Arrange("url, dead reused connections offered", $"{ReuseUrl}, 8");

        TransferResult result = await Handler(connector).ExecuteAsync(ReuseContext(new RecordingTransferEvents()));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Diagnostics.Assert("connect targets", 6, connector.Targets.Count);
        Assert.AreEqual(6, connector.Targets.Count);
    }
}

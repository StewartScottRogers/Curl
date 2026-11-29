using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins the times behind <c>%{time_pretransfer}</c>, <c>%{time_posttransfer}</c> and
/// <c>%{time_starttransfer}</c> of a <c>ws</c> upgrade whose reply head arrived, refused or accepted:
/// ready before the request, sent after it, first byte once the head is read. Measured against curl
/// 8.22.0 with <c>Record-CurlExchange.ps1 -Script</c> pausing before the reply (BL-6101).
/// </summary>
[TestClass]
public sealed class WsUpgradeFailureTimingTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string Head200 = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    [TestMethod]
    [DataRow(Head200, CurlExitCode.HttpReturnedError)]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: x\r\n\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow(Head101 + "\x81\x02hi", CurlExitCode.Ok)]
    public async Task ExecuteAsync_ReplyHeadArrives_TimesTheRequestAndTheReply(string reply, CurlExitCode expectedExitCode)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var connectTimings = new ConnectTimings(0, 0, 0, null);
        diagnostics.Arrange("reply", reply);

        TransferResult result = await HandlerOver(reply, connectTimings).ExecuteAsync(ContextOf(new CountingTimeProvider()));
        diagnostics.Act("result", result);

        TransferTimings timings = result.Report!.Timings!;
        diagnostics.Assert("exit code", expectedExitCode, result.ExitCode);
        Assert.AreEqual(expectedExitCode, result.ExitCode);
        Assert.AreSame(connectTimings, timings.Connect);
        Assert.IsGreaterThan(timings.Started, timings.RequestReady!.Value);
        Assert.IsGreaterThan(timings.RequestReady!.Value, timings.RequestSent!.Value);
        Assert.IsGreaterThan(timings.RequestSent!.Value, timings.FirstByteReceived!.Value);
        Assert.IsGreaterThan(timings.FirstByteReceived!.Value, timings.Completed);
    }

    [TestMethod]
    public async Task ConnectAndUpgradeOnlyAsync_UpgradeAccepted_TimesTheUpgrade()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("reply", Head101);

        WsUpgradeOutcome outcome = await HandlerOver(Head101, null).ConnectAndUpgradeOnlyAsync(ContextOf(new CountingTimeProvider()));
        diagnostics.Act("result", outcome.Result);

        TransferTimings timings = outcome.Result.Report!.Timings!;
        diagnostics.Assert("exit code", CurlExitCode.Ok, outcome.Result.ExitCode);
        Assert.IsGreaterThan(timings.FirstByteReceived!.Value, timings.Completed);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesBeforeTheReply_ReturnsNoReportToTime()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("reply", string.Empty);

        TransferResult result = await HandlerOver(string.Empty, null).ExecuteAsync(ContextOf(new CountingTimeProvider()));
        diagnostics.Act("result", result);

        diagnostics.Assert("exit code", CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.IsNull(result.Report);
    }

    private static WsProtocolHandler HandlerOver(string reply, ConnectTimings? timings)
    {
        byte[] bytes = [.. reply.Select(character => (byte)character)];
        ScriptedConnection connection = bytes.Length == 0 ? new() : new(bytes);
        return new(new RecordingConnector(ConnectResult.Connected(connection, timings)), new RecordingAuthenticator(), new FixedRandomSource());
    }

    private static TransferContext ContextOf(TimeProvider time) => new()
    {
        Url = CurlUrl.Parse("ws://example.test/x"),
        Output = new MemoryStream(),
        TimeProvider = time,
    };

    // Each timestamp is one later than the one before, so the order they were taken in shows.
    private sealed class CountingTimeProvider : TimeProvider
    {
        private long ticks;

        public override long GetTimestamp() => Interlocked.Increment(ref ticks);
    }
}

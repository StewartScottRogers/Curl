using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7280 (ADR-1852), measured with curl 8.24.0 on Windows and Linux: <c>--http3</c> starts TCP half the
/// happy-eyeballs timeout after the ClientHello went out when the QUIC server has sent nothing at all, both attempts
/// share one <c>--connect-timeout</c>, and no attempt or connection outlives the race.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string HandshakeExpired = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";

    private static readonly TimeSpan OneMillisecond = TimeSpan.FromMilliseconds(1);

    private static readonly TimeSpan SoftTimeout = TimeSpan.FromMilliseconds(100);

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "a later QUIC attempt")]
    [DataRow(true, DisplayName = "the process's first QUIC attempt, with its cold-start allowance")]
    public async Task ExecuteAsync_Http3ServerSilent_StartsTcpHalfTheHappyEyeballsTimeoutAfterTheClientHello(bool isColdStart)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        HttpProtocolHandler handler = isColdStart ? ColdStartHandler(connector, new QuicColdStartGate()) : RaceHandler(connector);

        Task<TransferResult> transfer = handler.ExecuteAsync(RaceContext(time)).AsTask();
        await SendClientHelloAsync(connector, time);
        time.Advance(SoftTimeout - OneMillisecond);
        Assert.IsFalse(connector.TcpStarted.IsCompleted);
        time.Advance(OneMillisecond);
        await connector.TcpStarted.WaitAsync(TestContext.CancellationToken);

        Assert.IsFalse(connector.QuicResult.Task.IsCompleted, "QUIC is still pending.");
        connector.TcpResult.SetResult(ConnectResult.Connected(Connection("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", 65536)));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new Version(1, 1), result.Report!.HttpVersion);
        Assert.IsTrue(connector.QuicToken.IsCancellationRequested);
        FakeMultiplexedConnection lateQuic = new();
        connector.QuicResult.SetResult(MultiplexedConnectResult.Connected(lateQuic, null));
        await lateQuic.Disposed.WaitAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, 200, DisplayName = "a later QUIC attempt")]
    [DataRow(true, 1200, DisplayName = "the process's first QUIC attempt, with its cold-start allowance")]
    public async Task ExecuteAsync_Http3ServerAnswersButTheHandshakeDragsOn_StartsTcpAfterTheWholeHeadStart(bool isColdStart, int headStartMilliseconds)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        HttpProtocolHandler handler = isColdStart ? ColdStartHandler(connector, new QuicColdStartGate()) : RaceHandler(connector);

        Task<TransferResult> transfer = handler.ExecuteAsync(RaceContext(time)).AsTask();
        await SendClientHelloAsync(connector, time);
        connector.QuicTarget!.QuicConnectProgress!.ReportServerAnswered();
        time.Advance(TimeSpan.FromMilliseconds(headStartMilliseconds) - OneMillisecond);
        Assert.IsFalse(connector.TcpStarted.IsCompleted);
        time.Advance(OneMillisecond);
        await connector.TcpStarted.WaitAsync(TestContext.CancellationToken);

        connector.QuicResult.SetResult(MultiplexedConnectResult.Connected(Http3OkConnection(), null));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new Version(3, 0), result.Report!.HttpVersion);
        Assert.IsTrue(connector.TcpToken.IsCancellationRequested);
        ScriptedConnection lateTcp = Connection(string.Empty, 65536);
        connector.TcpResult.SetResult(ConnectResult.Connected(lateTcp));
        await lateTcp.Disposed.WaitAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "QUIC times out at the limit too")]
    [DataRow(true, DisplayName = "QUIC's own handshake timeout ends it earlier")]
    public async Task ExecuteAsync_Http3NeitherAttemptConnects_EndsBothAtOneConnectTimeoutWithTheQuicAttemptsMessage(bool quicEndsEarlier)
    {
        CurlExitCode quicExit = quicEndsEarlier ? CurlExitCode.SendError : CurlExitCode.OperationTimedOut;
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await SendClientHelloAsync(connector, time);
        time.Advance(SoftTimeout);
        await connector.TcpStarted.WaitAsync(TestContext.CancellationToken);
        await time.TimerCreatedAsync(RaceConnectTimeout - SoftTimeout).WaitAsync(TestContext.CancellationToken);
        MultiplexedConnectResult quicFailure = MultiplexedConnectResult.Failed(quicExit, HandshakeExpired);
        using CancellationTokenRegistration quicTimesOut = connector.QuicToken.Register(() => connector.QuicResult.TrySetResult(quicFailure));
        if (quicEndsEarlier)
        {
            connector.QuicResult.SetResult(quicFailure);
            await time.TimerDisposedAsync(RaceConnectTimeout).WaitAsync(TestContext.CancellationToken);
        }

        using CancellationTokenRegistration tcpTimesOut = connector.TcpToken.Register(() => connector.TcpResult.TrySetResult(ConnectResult.Failed(CurlExitCode.OperationTimedOut, "Connection timeout after 60000 ms")));
        time.Advance(RaceConnectTimeout - SoftTimeout - OneMillisecond);
        Assert.IsFalse(connector.TcpToken.IsCancellationRequested);
        time.Advance(OneMillisecond);
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual((quicExit, HandshakeExpired), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3QuicFailsHalfWayThroughTheConnectTimeout_GivesTcpTheOtherHalf()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        TimeSpan half = RaceConnectTimeout / 2;

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time, options: LateTcp)).AsTask();
        await connector.QuicStarted.WaitAsync(TestContext.CancellationToken);
        time.Advance(half);
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "QUIC: recvfrom() unexpectedly returned -1"));
        await connector.TcpStarted.WaitAsync(TestContext.CancellationToken);
        await time.TimerCreatedAsync(half).WaitAsync(TestContext.CancellationToken);
        using CancellationTokenRegistration tcpTimesOut = connector.TcpToken.Register(() => connector.TcpResult.TrySetCanceled());
        time.Advance(half - OneMillisecond);
        Assert.IsFalse(connector.TcpToken.IsCancellationRequested);
        time.Advance(OneMillisecond);
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.RecvError, "Connection timeout after 60000 ms"), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "--connect-timeout")]
    [DataRow(true, DisplayName = "-m")]
    public async Task ExecuteAsync_Http3LimitPassesBeforeTcpMayStart_FailsAsQuicDoesAndNeverStartsTcp(bool isMaxTime)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(RaceUrl),
            Output = new MemoryStream(),
            Events = events,
            TimeProvider = time,
            ConnectTimeout = isMaxTime ? null : RaceConnectTimeout,
            MaxTime = isMaxTime ? RaceConnectTimeout : null,
            Http = LateTcp with { Version = HttpVersionPreference.Http3 },
        };

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(context).AsTask();
        await connector.QuicStarted.WaitAsync(TestContext.CancellationToken);
        using CancellationTokenRegistration quicTimesOut = connector.QuicToken.Register(() => connector.QuicResult.TrySetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, HandshakeExpired)));
        time.Advance(RaceConnectTimeout);
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.OperationTimedOut, HandshakeExpired), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual(0, connector.TcpConnects);
        Assert.AreEqual(!isMaxTime, events.Info.Contains("Connection time-out"));
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3MaxTimePassedBeforeTheQuicDial_WritesConnectionTimeOutAfterItsLines()
    {
        // curl 8.24.0 --http3 -m 0.001 (BL-7279).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(RaceUrl),
            Output = new MemoryStream(),
            Events = events,
            TimeProvider = time,
            MaxTime = RaceConnectTimeout,
            Http = LateTcp with { Version = HttpVersionPreference.Http3 },
        };

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(context).AsTask();
        await connector.QuicStarted.WaitAsync(TestContext.CancellationToken);
        using CancellationTokenRegistration quicTimesOut = connector.QuicToken.Register(() => connector.QuicResult.TrySetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, "Connection timeout after 60000 ms")));
        time.Advance(RaceConnectTimeout);
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        Assert.AreEqual((CurlExitCode.OperationTimedOut, "Connection timeout after 60000 ms"), (result.ExitCode, result.ErrorMessage));
        Assert.Contains("Connection time-out", events.Info);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3TransferCancelledDuringTheRace_CancelsBothAttemptsAndDisposesWhatTheyStillOpen()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        using CancellationTokenSource cancelled = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(RaceUrl),
            Output = new MemoryStream(),
            TimeProvider = time,
            ConnectTimeout = RaceConnectTimeout,
            CancellationToken = cancelled.Token,
            Http = new() { Version = HttpVersionPreference.Http3 },
        };

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(context).AsTask();
        await SendClientHelloAsync(connector, time);
        time.Advance(SoftTimeout);
        await connector.TcpStarted.WaitAsync(TestContext.CancellationToken);
        await cancelled.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer.WaitAsync(TestContext.CancellationToken));

        Assert.IsTrue(connector.QuicToken.IsCancellationRequested);
        Assert.IsTrue(connector.TcpToken.IsCancellationRequested);
        FakeMultiplexedConnection lateQuic = new();
        ScriptedConnection lateTcp = Connection(string.Empty, 65536);
        connector.QuicResult.SetResult(MultiplexedConnectResult.Connected(lateQuic, null));
        connector.TcpResult.SetResult(ConnectResult.Connected(lateTcp));
        await lateQuic.Disposed.WaitAsync(TestContext.CancellationToken);
        await lateTcp.Disposed.WaitAsync(TestContext.CancellationToken);
    }

    // A happy-eyeballs timeout longer than the connect timeout, so TCP starts only when QUIC has ended.
    private static HttpRequestOptions LateTcp => new() { HappyEyeballsTimeout = RaceConnectTimeout * 10 };

    private const int RaceHangLimitMilliseconds = 10_000;

    /// <summary>Reports the QUIC attempt's ClientHello as sent and waits until the handler has started the soft timeout.</summary>
    private async Task SendClientHelloAsync(RacingConnector connector, FakeTimeProvider time)
    {
        await connector.QuicStarted.WaitAsync(TestContext.CancellationToken);
        connector.QuicTarget!.QuicConnectProgress!.ReportClientHelloSent();
        await time.TimerCreatedAsync(SoftTimeout).WaitAsync(TestContext.CancellationToken);
    }
}

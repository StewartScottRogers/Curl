using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <content><c>-m</c> ending both attempts of an <c>--http3</c> race writes one timeout line, as curl 8.24.0 does (measured, BL-7299).</content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string TimedOutLine = "Connection timed out after 60000 milliseconds";

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3MaxTimeEndsBothAttempts_WritesTheTimedOutLineOnce()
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
            MaxTime = RaceConnectTimeout,
            Http = new() { Version = HttpVersionPreference.Http3 },
        };

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(context).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        using CancellationTokenRegistration quicTimesOut = connector.QuicToken.Register(() =>
        {
            connector.QuicTarget!.Events.ReportInfo(TimedOutLine);
            connector.QuicResult.TrySetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, TimedOutLine));
        });
        using CancellationTokenRegistration tcpTimesOut = connector.TcpToken.Register(() =>
        {
            connector.TcpTarget!.Events.ReportInfo("Connection timed out after 60009 milliseconds");
            connector.TcpResult.TrySetResult(ConnectResult.Failed(CurlExitCode.OperationTimedOut, "Connection timed out after 60009 milliseconds"));
        });
        time.Advance(RaceConnectTimeout);
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        string[] lines = [.. events.Info.Where(line => line.StartsWith("Connection timed out after ", StringComparison.Ordinal))];
        Assert.HasCount(1, lines);
        Assert.AreEqual(lines[0], result.ErrorMessage);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3RaceFailingWithAnotherCode_KeepsItsErrorThoughATimedOutLineWasWritten()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.QuicTarget!.Events.ReportInfo(TimedOutLine);
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "QUIC: recv failed"));
        connector.TcpResult.SetResult(ConnectResult.Refused("Failed to connect"));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreNotEqual(TimedOutLine, result.ErrorMessage);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3RaceEndedByQuicsExpiry_KeepsThatErrorThoughATimedOutLineWasWritten()
    {
        const string Expiry = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.QuicTarget!.Events.ReportInfo(TimedOutLine);
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, Expiry));
        connector.TcpResult.SetResult(ConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, "refused"));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(Expiry, result.ErrorMessage);
    }

    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3RaceWonAfterATimedOutLineWasWritten_Succeeds()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.QuicTarget!.Events.ReportInfo(TimedOutLine);
        connector.TcpResult.SetResult(ConnectResult.Connected(Connection("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", 65536)));
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, TimedOutLine));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }
}

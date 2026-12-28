using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// A connect that a time limit ends is worded from the limit that passed and the phase the connect was in then, not from
/// what the cancelled connector answers, nor from whether it answers at all (BL-7551, ADR-2019).
/// </summary>
[TestClass]
public sealed class HttpConnectLimitWordingTests
{
    [TestMethod]
    [DataRow(ConnectPhase.HandshakingOverTcp, false, "Connection timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.HandshakingOverTcp, true, "Connection timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.Dialling, false, "Connection timeout after 1000 ms")]
    [DataRow(ConnectPhase.Dialling, true, "Connection timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.AwaitingConnectReply, false, "Proxy CONNECT aborted due to timeout")]
    [DataRow(ConnectPhase.AwaitingConnectReply, true, "Connection timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.ResolvingName, false, "Resolving timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.ResolvingName, true, "Resolving timed out after 1000 milliseconds")]
    [DataRow(ConnectPhase.ResolvingNameOverHttps, false, "Connection timeout after 1000 ms")]
    [DataRow(ConnectPhase.ResolvingNameOverHttps, true, "Resolving timed out after 1000 milliseconds")]
    public async Task ExecuteAsync_ConnectorNeverAnswersItsCancellation_SaysWhatCurlSaysOnceTheGraceHasPassed(ConnectPhase phase, bool isMaxTime, string expected)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RecordingTransferEvents events = new();
        LateConnector connector = new() { Phase = phase };
        TimeSpan limit = TimeSpan.FromSeconds(1);

        Task<TransferResult> transfer = TransferAsync(connector, time, events, isMaxTime ? null : limit, isMaxTime ? limit : null);
        await connector.Started;
        time.Advance(limit);
        await GraceStartedOrEndedAsync(transfer, time);
        bool endedBeforeTheGrace = transfer.IsCompleted;
        time.Advance(HttpTransferDeadline.ConnectorUnwindGrace);
        TransferResult result = await transfer;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
        Assert.AreEqual(expected, events.Info[0]);
        Assert.IsFalse(endedBeforeTheGrace, "The connector's time to answer did not run on the transfer's clock.");
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectorAnswersItsCancellationLate_KeepsTheWordsOfTheLimit()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        LateConnector connector = new() { Phase = ConnectPhase.HandshakingOverTcp };

        Task<TransferResult> transfer = TransferAsync(connector, time, new RecordingTransferEvents(), TimeSpan.FromSeconds(1), null);
        await connector.Started;
        time.Advance(TimeSpan.FromSeconds(1));
        await GraceStartedOrEndedAsync(transfer, time);
        time.Advance(HttpTransferDeadline.ConnectorUnwindGrace - TimeSpan.FromMilliseconds(1));
        connector.Fail(new OperationCanceledException());
        TransferResult result = await transfer;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1000 milliseconds", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(999.5, "Connection timed out after 1000 milliseconds", DisplayName = "-m ran out first")]
    [DataRow(1000.0, "Connection timeout after 1000 ms", DisplayName = "--connect-timeout ran out first")]
    public async Task ExecuteAsync_BothLimitsHavePassedWhenHeard_TakesTheOneThatRanOutFirst(double maxTimeMilliseconds, string expected)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        LateConnector connector = new();

        // The -m timer waits whole milliseconds, so the connect timeout's fires first either way.
        Task<TransferResult> transfer = TransferAsync(
            connector, time, new RecordingTransferEvents(), TimeSpan.FromMilliseconds(999.9), TimeSpan.FromMilliseconds(maxTimeMilliseconds));
        await connector.Started;
        time.Advance(TimeSpan.FromSeconds(1));
        connector.Fail(new OperationCanceledException());
        TransferResult result = await transfer;

        Assert.AreEqual(expected, result.ErrorMessage);
    }

    // Ends at the transfer's end too, so a transfer that waits on another clock fails on its words and not by hanging.
    private static Task GraceStartedOrEndedAsync(Task transfer, FakeTimeProvider time) =>
        Task.WhenAny(transfer, time.TimerCreatedAsync(HttpTransferDeadline.ConnectorUnwindGrace));

    private static Task<TransferResult> TransferAsync(IConnector connector, FakeTimeProvider time, RecordingTransferEvents events, TimeSpan? connectTimeout, TimeSpan? maxTime) =>
        new HttpProtocolHandler(connector, new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("https://192.0.2.20:1/"),
                Output = new MemoryStream(),
                TimeProvider = time,
                Events = events,
                ConnectTimeout = connectTimeout,
                MaxTime = maxTime,
            })
            .AsTask();
}

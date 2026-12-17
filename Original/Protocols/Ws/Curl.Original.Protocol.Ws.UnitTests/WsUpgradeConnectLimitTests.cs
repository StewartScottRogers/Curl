using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins that <c>--connect-timeout</c> also bounds the wait for the upgrade reply, as curl 8.24.0 (case 1925,
/// measured BL-6807 with <c>Record-CurlExchange.ps1 -Script</c>: a server that reads and pauses 9 s, with
/// <c>--connect-timeout 1 --max-time 6</c>, ends at 1005 ms with exit 28 and
/// <c>Operation timed out after 1005 milliseconds with 0 bytes received</c>).
/// </summary>
[TestClass]
public sealed class WsUpgradeConnectLimitTests
{
    [TestMethod]
    public async Task ExecuteAsync_ServerNeverAnswersTheUpgrade_EndsAtTheConnectTimeoutWithExit28()
    {
        var clock = new ExpiringTimersTimeProvider();
        TransferContext context = ContextOver(clock, connectTimeout: TimeSpan.FromSeconds(1));

        TransferResult result = await HandlerOver(new SilentServerConnection()).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Operation timed out after 1000 milliseconds with 0 bytes received", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(1) }, clock.DueTimes);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeAlreadySpentConnecting_ShortensTheWaitForTheUpgradeReply()
    {
        var clock = new ExpiringTimersTimeProvider();
        TransferContext context = ContextOver(clock, connectTimeout: TimeSpan.FromSeconds(10));
        clock.Now = TimeSpan.Zero;
        var connector = new ClockAdvancingConnector(clock, TimeSpan.FromSeconds(4), new SilentServerConnection());
        var handler = new WsProtocolHandler(connector, new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual("Operation timed out after 10000 milliseconds with 0 bytes received", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(6) }, clock.DueTimes);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoConnectTimeoutGiven_WaitsForTheUpgradeReplyForCurlsDefault300Seconds()
    {
        var clock = new ExpiringTimersTimeProvider();
        TransferContext context = ContextOver(clock, connectTimeout: null);

        TransferResult result = await HandlerOver(new SilentServerConnection()).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(300) }, clock.DueTimes);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledWhileWaitingForTheUpgradeReply_IsStillTheCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
        TransferContext context = ContextOver(TimeProvider.System, connectTimeout: TimeSpan.FromMinutes(5), cancellation.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await HandlerOver(new SilentServerConnection()).ExecuteAsync(context));
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutZero_TakesCurlsDefault300Seconds()
    {
        var clock = new ExpiringTimersTimeProvider();

        await HandlerOver(new SilentServerConnection()).ExecuteAsync(ContextOver(clock, connectTimeout: TimeSpan.Zero));

        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(300) }, clock.DueTimes);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTakingLongerThanTheConnectTimeout_EndsTheUpgradeWaitAtOnce()
    {
        var clock = new ExpiringTimersTimeProvider();
        var connector = new ClockAdvancingConnector(clock, TimeSpan.FromSeconds(3), new SilentServerConnection());
        var handler = new WsProtocolHandler(connector, new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(ContextOver(clock, connectTimeout: TimeSpan.FromSeconds(2)));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.IsEmpty(clock.DueTimes);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledAsTheConnectTimeoutPasses_IsTheCancellationNotTheTimeout()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        TransferContext context = ContextOver(new ExpiringTimersTimeProvider(), connectTimeout: TimeSpan.FromSeconds(1), cancellation.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await HandlerOver(new SilentServerConnection()).ExecuteAsync(context));
    }

    private static WsProtocolHandler HandlerOver(IConnection connection) =>
        new(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());

    private static TransferContext ContextOver(TimeProvider clock, TimeSpan? connectTimeout, CancellationToken cancellationToken = default) =>
        new() { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), TimeProvider = clock, ConnectTimeout = connectTimeout, CancellationToken = cancellationToken };

    // A connector whose connect takes the given time on the clock, as a slow handshake does.
    private sealed class ClockAdvancingConnector(ExpiringTimersTimeProvider clock, TimeSpan connectTime, IConnection connection) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            clock.Now += connectTime;
            return ValueTask.FromResult(ConnectResult.Connected(connection, null));
        }
    }
}

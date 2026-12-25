using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins the lines a QUIC dial, and a CONNECT-UDP proxy tunnel, that a time limit ends reports, even when the
/// cancellation arrives with some of the limit still to run, as it does on Linux (BL-6072, ADR-1457). curl 8.24.0
/// <c>--http3-only -sv</c> against a silent peer prints, at <c>-m</c>, <c>Connection timed out after &lt;n&gt;
/// milliseconds</c> alone and, at <c>--connect-timeout</c>, ngtcp2's handshake timeout, <c>Connection timeout after
/// &lt;n&gt; ms</c> and <c>Failed to connect to</c>, the first of them its error (BL-7130).
/// </summary>
[TestClass]
public sealed class QuicTimedOutLineTests
{
    private static readonly IPAddress PeerAddress = IPAddress.Parse("192.0.2.20");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(2997, 3000, DisplayName = "-m 3, 3 ms early")]
    [DataRow(2500, 3000, DisplayName = "-m 3, 500 ms early")]
    [DataRow(3004, 3004, DisplayName = "-m 3, after the limit")]
    public async Task ConnectMultiplexedAsync_WhenMaxTimeCancelsTheQuicDialAtTheLimit_ReportsTheTimedOutLine(int elapsed, int reported)
    {
        using var maxTime = new CancellationTokenSource();
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time, isConnectLimitMaxTime: true);
        Diagnostics.Arrange("elapsed of a 3000 ms limit", elapsed);

        var connecting = connector.ConnectMultiplexedAsync(Target(events), maxTime.Token).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(elapsed);
        await maxTime.CancelAsync();
        var result = await connecting;

        AssertTimedOutLine(result, events, $"Connection timed out after {reported} milliseconds");
        Assert.IsTrue(opener.Opened.Single().IsDisposed);
    }

    [TestMethod]
    [DataRow(2997, 3000, DisplayName = "--connect-timeout 3, cancelled 3 ms early")]
    [DataRow(3004, 3004, DisplayName = "--connect-timeout 3, cancelled after the limit")]
    public async Task ConnectMultiplexedAsync_WhenTheConnectTimeoutEndsTheSilentHandshake_ReportsNgtcp2sTimeoutAndFailedToConnect(int elapsed, int reported)
    {
        using var deadline = new CancellationTokenSource();
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time);
        Diagnostics.Arrange("elapsed of a 3000 ms limit", elapsed);

        var connecting = connector.ConnectMultiplexedAsync(Target(events), deadline.Token).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(elapsed);
        await deadline.CancelAsync();
        var result = await connecting;

        AssertHandshakeTimedOut(result, events, reported);
        Assert.IsTrue(opener.Opened.Single().IsDisposed);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheLimitIsMaxTime_ReportsTheTimedOutAfterMillisecondsLine()
    {
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time, isConnectLimitMaxTime: true);

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(3004);
        var result = await connecting;

        AssertTimedOutLine(result, events, "Connection timed out after 3004 milliseconds");
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheHandshakeTimerFiresBeforeTheClockReadsTheLimit_ReportsTheLimit()
    {
        var time = new EarlyTimerTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time);
        Diagnostics.Arrange("handshake timer", "fires at 2998 of 3000 ms");

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.FireTimerAt(2998);
        var result = await connecting;

        AssertHandshakeTimedOut(result, events, 3000);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheCallerCancelsTheQuicDialWellBeforeTheLimit_LetsTheCancellationEscape()
    {
        using var caller = new CancellationTokenSource();
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time);
        Diagnostics.Arrange("elapsed of a 3000 ms limit", 2499);

        var connecting = connector.ConnectMultiplexedAsync(Target(events), caller.Token).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(2499);
        await caller.CancelAsync();
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => connecting);

        Diagnostics.Act("exception", exception.GetType().Name);
        Diagnostics.Assert("timed out lines", 0, events.Info.Count(IsTimedOutLine));
        Assert.DoesNotContain(IsTimedOutLine, events.Info);
        Assert.IsTrue(opener.Opened.Single().IsDisposed);
    }

    [TestMethod]
    [DataRow(2997, 3000, DisplayName = "-m 3, 3 ms early")]
    [DataRow(2500, 3000, DisplayName = "-m 3, 500 ms early")]
    [DataRow(3004, 3004, DisplayName = "-m 3, after the limit")]
    public async Task ConnectMultiplexedAsync_WhenMaxTimeCancelsTheUdpProxyTunnelAtTheLimit_ReportsTheTimedOutLine(int elapsed, int reported)
    {
        using var maxTime = new CancellationTokenSource();
        var time = new ManualTimeProvider();
        var dialer = new StallingTcpDialer
        {
            OnStalled = () =>
            {
                time.Advance(elapsed);
                maxTime.Cancel();
            },
        };
        var events = new RecordingTransferEvents();
        var connector = Connector(dialer, new QuicServerChannelOpener(), time, isConnectLimitMaxTime: true);
        var proxied = Target(events) with { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.example", 3128, null) };
        Diagnostics.Arrange("elapsed of a 3000 ms limit", elapsed);

        var result = await connector.ConnectMultiplexedAsync(proxied, maxTime.Token);

        AssertTimedOutLine(result, events, $"Connection timed out after {reported} milliseconds");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "--connect-timeout")]
    [DataRow(true, DisplayName = "-m")]
    public async Task ConnectMultiplexedAsync_WhenTheResolveUsesTheLimitUp_NamesTheFirstAddressThenTimesOut(bool isMaxTime)
    {
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, time, isMaxTime, new CallbackDnsResolver(_ => time.Advance(3000)));

        var result = await connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None);

        AssertTimedOutBeforeTheDial(result, events, "quic.test");
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    [DataRow("192.0.2.20")]
    [DataRow("localhost")]
    public async Task ConnectMultiplexedAsync_WhenTheLimitPassedBeforeAHostThatNeedsNoLookUp_NamesItsAddressThenTimesOut(string host)
    {
        using var deadline = new CancellationTokenSource();
        await deadline.CancelAsync();
        var time = new ManualTimeProvider();
        var events = new RecordingTransferEvents();
        var resolver = new CallbackDnsResolver(token =>
        {
            time.Advance(3000);
            token.ThrowIfCancellationRequested();
        });
        var connector = Connector(new FakeTcpDialer(), new QuicServerChannelOpener(), time, resolver: resolver);

        var result = await connector.ConnectMultiplexedAsync(Target(events, host), deadline.Token);

        AssertTimedOutBeforeTheDial(result, events, host);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheCallerHasCancelledBeforeAnAddressLiteralIsDialled_LetsTheCancellationEscape()
    {
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(new FakeTcpDialer(), opener, new ManualTimeProvider());

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectMultiplexedAsync(Target(events, "192.0.2.20"), new CancellationToken(canceled: true)));

        Assert.IsTrue(opener.Opened.Single().IsDisposed);
        Assert.DoesNotContain(IsTimedOutLine, events.Info);
    }

    private static void AssertTimedOutBeforeTheDial(MultiplexedConnectResult result, RecordingTransferEvents events, string host)
    {
        Assert.AreEqual((CurlExitCode.OperationTimedOut, "Connection timeout after 3000 ms"), (result.ExitCode, result.ErrorMessage));
        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying 192.0.2.20:443...",
                "Connection timeout after 3000 ms",
                $"Failed to connect to {host}:443 after 3000 ms: Timeout was reached",
            },
            events.Info.TakeLast(3).ToArray());
    }

    private static bool IsTimedOutLine(string line) => line.StartsWith("Connection timed out", StringComparison.Ordinal);

    private static ConnectTarget Target(ITransferEvents events, string host = "quic.test") =>
        new(host, 443, UseTls: true) { PoolScheme = "https", Events = events };

    private static TcpConnector Connector(ITcpDialer dialer, QuicServerChannelOpener opener, TimeProvider time, bool isConnectLimitMaxTime = false, IDnsResolver? resolver = null) =>
        new(
            resolver ?? new FakeDnsResolver(PeerAddress),
            dialer,
            new FakeTlsProvider(),
            time,
            connectTimeout: TimeSpan.FromSeconds(3),
            quicDialer: new QuicDialer(opener, new TlsClientOptions(Insecure: true), true, time, SystemTlsRandomSource.Instance))
        {
            IsConnectLimitMaxTime = isConnectLimitMaxTime,
        };

    private void AssertTimedOutLine(MultiplexedConnectResult result, RecordingTransferEvents events, string line)
    {
        Diagnostics.Act("error message", result.ErrorMessage);
        Diagnostics.Assert("exit code", CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(line, result.ErrorMessage);
        Assert.AreEqual(line, events.Info[^1]);
    }

    private void AssertHandshakeTimedOut(MultiplexedConnectResult result, RecordingTransferEvents events, int milliseconds)
    {
        const string expired = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";
        Diagnostics.Act("error message", result.ErrorMessage);
        Diagnostics.Assert("exit code", CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(expired, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[]
            {
                expired,
                $"Connection timeout after {milliseconds} ms",
                $"Failed to connect to quic.test:443 after {milliseconds} ms: Timeout was reached",
            },
            events.Info.TakeLast(3).ToArray());
    }

    /// <summary>Answers every host with the peer's address, after <paramref name="onLookUp" /> has seen the look-up's token.</summary>
    private sealed class CallbackDnsResolver(Action<CancellationToken> onLookUp) : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            onLookUp(cancellationToken);
            return ValueTask.FromResult<IReadOnlyList<IPAddress>>([PeerAddress]);
        }
    }

    /// <summary>
    /// A clock in milliseconds whose 3 s timer the test fires while the clock still reads less than
    /// its due time, as a Linux timer on the coarse monotonic clock can. No other timer fires.
    /// </summary>
    private sealed class EarlyTimerTimeProvider : TimeProvider
    {
        private long now;

        private Action fire = () => { };

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => now;

        public void FireTimerAt(long timestamp)
        {
            now = timestamp;
            fire();
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == TimeSpan.FromSeconds(3))
            {
                fire = () => callback(state);
            }

            return new IdleTimer();
        }

        private sealed class IdleTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

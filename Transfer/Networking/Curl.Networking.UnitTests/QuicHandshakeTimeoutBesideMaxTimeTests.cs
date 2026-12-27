using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins which time ends a silent QUIC handshake under a <c>-m</c> longer than 10 seconds: ngtcp2's own 10 second
/// handshake timeout, unless a <c>--connect-timeout</c> was given, which then replaces it (BL-7354). Measured with
/// curl 8.24.0 <c>--http3-only</c>: <c>-m 25</c> is exit 55 after 10 s, <c>--connect-timeout 30 -m 13</c> exit 28 after 13 s.
/// </summary>
[TestClass]
public sealed class QuicHandshakeTimeoutBesideMaxTimeTests
{
    private static readonly TimeSpan MaxTime = TimeSpan.FromSeconds(25);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenMaxTimeIsOverTenSecondsAndNoConnectTimeoutWasGiven_FailsWithExit55AtTenSeconds()
    {
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, time, givenConnectTimeout: null);

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(10000);
        var result = await connecting;

        Diagnostics.Act("error message", result.ErrorMessage);
        const string failed = "Failed to connect to quic.test:443 after 10000 ms: Failed sending data to the peer";
        Assert.AreEqual((CurlExitCode.SendError, failed), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual(failed, events.Info[^1]);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheConnectTimeoutGivenIsLongerThanMaxTime_TimesOutAtMaxTime()
    {
        var time = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, time, givenConnectTimeout: TimeSpan.FromSeconds(30));

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        time.Advance(10000);
        time.Advance(15000);
        var result = await connecting;

        Diagnostics.Act("error message", result.ErrorMessage);
        Assert.AreEqual((CurlExitCode.OperationTimedOut, "Connection timed out after 25000 milliseconds"), (result.ExitCode, result.ErrorMessage));
    }

    private static ConnectTarget Target(ITransferEvents events) =>
        new("quic.test", 443, UseTls: true) { PoolScheme = "https", Events = events };

    private static TcpConnector Connector(QuicServerChannelOpener opener, TimeProvider time, TimeSpan? givenConnectTimeout) =>
        new(
            new FakeDnsResolver(IPAddress.Parse("192.0.2.20")),
            new FakeTcpDialer(),
            new FakeTlsProvider(),
            time,
            connectTimeout: MaxTime,
            quicDialer: new QuicDialer(opener, new TlsClientOptions(Insecure: true), true, time, SystemTlsRandomSource.Instance))
        {
            IsConnectLimitMaxTime = true,
            GivenConnectTimeout = givenConnectTimeout,
        };
}

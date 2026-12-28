using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The words of an HTTP/3 connect that fails inside a CONNECT-UDP tunnel (BL-7394, ADR-1986), measured with
/// curl 8.24.0's Windows build on 2026-12-26 through a proxy whose tunnel works: the failure's own words, with no
/// <c>QUIC connect to</c> or <c>Failed to connect to</c> line.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheProxyClosesTheTunnel_FailsWithTheRecvFailureLineAlone()
    {
        // curl: (56) Recv failure: Connection was reset
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, null);
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => proxy), TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.RecvError, "Recv failure: Connection was reset");
        CollectionAssert.Contains(events.Info, "Recv failure: Connection was reset");
        Assert.IsTrue(proxy.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheTunnelCarriesACapsuleCurlDoesNotTake_FailsWithExit56sWords()
    {
        // A capsule of type 33: curl: (56) Failure when receiving data from the peer
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply + "!\u0001\0", null) { StaysSilent = true };
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => proxy), TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.RecvError, "Failure when receiving data from the peer");
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheCertificateIsRefusedInTheTunnel_FailsWithExit60sWords()
    {
        // curl: (60) SSL peer certificate or SSH remote key was not OK, with no reason line under -v.
        var time = new ManualTimeProvider();
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, Server());
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(TunnelProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => proxy },
            new FakeTlsProvider(),
            time,
            proxyTunnelOptions: HttpProxyTunnelOptions.Default,
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: false), true, time, SystemTlsRandomSource.Instance));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.PeerFailedVerification, "SSL peer certificate or SSH remote key was not OK");
        CollectionAssert.DoesNotContain(events.Info, string.Empty);
    }

    [TestMethod]
    [DataRow(null, 10000, DisplayName = "ngtcp2's own 10 s")]
    [DataRow(3000, 3000, DisplayName = "--connect-timeout 3")]
    public async Task ConnectMultiplexedAsync_WhenTheTunnelStaysSilent_FailsWithExit55sHandshakeExpiry(int? connectTimeout, int elapsed)
    {
        // curl: (55) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT, --connect-timeout too.
        var time = new ManualTimeProvider();
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, null) { StaysSilent = true };
        var events = new RecordingTransferEvents();
        var connector = TunnelConnector(_ => proxy, time, connectTimeout: connectTimeout is { } limit ? TimeSpan.FromMilliseconds(limit) : null);

        var connecting = ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);
        await proxy.Waiting.Task;
        time.Advance(elapsed);
        var result = await connecting;

        AssertTunnelFailure(result, events, CurlExitCode.SendError, "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT");
        CollectionAssert.Contains(events.Info, "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT");
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted, "Send failure: Connection was aborted", DisplayName = "aborted")]
    [DataRow(SocketError.ConnectionReset, "Send failure: Connection was reset", DisplayName = "reset")]
    [DataRow(null, "Send failure: the write failed", DisplayName = "no socket error")]
    public async Task ConnectMultiplexedAsync_WhenAWriteToTheTunnelFails_FailsWithTheSendFailureLineAlone(SocketError? error, string message)
    {
        // A proxy that closes right after its 101: curl: (55) Send failure: Connection was aborted
        var cause = error is { } code ? new SocketException((int)code) : null;
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, null) { StaysSilent = true, CapsuleWriteFailure = new IOException("the write failed", cause) };
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => proxy), TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.SendError, message);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenAWriteToTheTunnelIsAbortedOffWindows_WordsTheSocketErrorAsThatPlatformDoes()
    {
        var time = new ManualTimeProvider();
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, null) { StaysSilent = true, CapsuleWriteFailure = new IOException("the write failed", new SocketException((int)SocketError.ConnectionAborted)) };
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(TunnelProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => proxy },
            new FakeTlsProvider(),
            time,
            proxyTunnelOptions: HttpProxyTunnelOptions.Default,
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), false, time, SystemTlsRandomSource.Instance));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.SendError, "Send failure: " + ConnectFailureReason.Describe(new SocketException((int)SocketError.ConnectionAborted), false));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenMaxTimeEndsASilentTunnelHandshake_FailsWithExit28sLine()
    {
        // curl -m 5: curl: (28) Connection timed out after 5014 milliseconds
        var time = new ManualTimeProvider();
        var proxy = new CapsuleQuicProxyConnection(UpgradeReply, null) { StaysSilent = true };
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(TunnelProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => proxy },
            new FakeTlsProvider(),
            time,
            proxyTunnelOptions: HttpProxyTunnelOptions.Default,
            connectTimeout: TimeSpan.FromSeconds(5),
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), true, time, SystemTlsRandomSource.Instance))
        {
            IsConnectLimitMaxTime = true,
        };

        var connecting = ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);
        await proxy.Waiting.Task;
        time.Advance(5000);
        var result = await connecting;

        AssertTunnelFailure(result, events, CurlExitCode.OperationTimedOut, "Connection timed out after 5000 milliseconds");
    }

    private void AssertTunnelFailure(MultiplexedConnectResult result, RecordingTransferEvents events, CurlExitCode exitCode, string message)
    {
        ActEvents(events);
        Diagnostics.Assert("exit code", exitCode, result.ExitCode);
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.IsNull(result.Connection);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("QUIC connect to", StringComparison.Ordinal) || line.StartsWith("Failed to connect to", StringComparison.Ordinal)));
    }
}

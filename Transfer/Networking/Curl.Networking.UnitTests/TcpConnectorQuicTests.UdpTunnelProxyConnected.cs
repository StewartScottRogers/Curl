using System.Net.Sockets;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Whether a QUIC connect through an HTTP proxy that failed or was cancelled had its TCP connection to the proxy open,
/// which curl 8.24.0 counts in <c>%{num_connects}</c> with or without a reply, and how <c>--connect-timeout</c> words a
/// proxy that stays silent (BL-7598, ADR-2039), measured on Windows and Linux with <c>--http3-only -p -x</c>.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("", DisplayName = "no reply")]
    [DataRow("garbage: x\r\n\r\n", DisplayName = "a first line that is no status line")]
    [DataRow("HTTP/1.1 403 No\r\nContent-Length: 0\r\n\r\n", DisplayName = "refused")]
    [DataRow("HTTP/1.1 200 OK\r\nCapsule-Protocol: ?1\r\n\r\n", DisplayName = "opened, then closed")]
    public async Task ConnectMultiplexedAsync_WhenTheConnectedProxyOpensNoWorkingTunnel_SaysTheProxyWasConnected(string reply)
    {
        var connector = TunnelConnector(_ => new CapsuleQuicProxyConnection(reply, null));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(), writesErrorMessage: false);

        Assert.IsNull(result.Connection);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheProxyRefusesTheTcpConnection_SaysNoProxyWasConnected()
    {
        var connector = TunnelConnector(_ => throw new SocketException((int)SocketError.ConnectionRefused));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(), writesErrorMessage: false);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsFalse(result.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheUdpTunnelWorks_ReportsNoFailedConnection()
    {
        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => new CapsuleQuicProxyConnection(UpgradeReply, Server())), TunnelTarget());

        await using var connection = result.Connection!;
        Assert.IsFalse(result.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenCancelledBeforeTheProxyIsConnected_CarriesNothing()
    {
        var connector = TunnelConnector(_ => throw new OperationCanceledException());

        var canceled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectMultiplexedAsync(TunnelTarget(), CancellationToken.None));

        Assert.IsNull(ConnectResult.CarriedBy(canceled));
    }

    [TestMethod]
    [DataRow("", DisplayName = "no reply")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nB", DisplayName = "a head that does not end")]
    public async Task ConnectMultiplexedAsync_WhenTheConnectTimeoutPassesBeforeTheReplyEnds_FailsWithTheConnectsWords(string reply)
    {
        var proxy = new CapsuleQuicProxyConnection(reply, null) { StaysSilent = true };

        var (result, events) = await EndedByLimitAsync(proxy, isMaxTime: false);

        AssertTunnelFailure(result, events, CurlExitCode.OperationTimedOut, "Proxy CONNECT aborted due to timeout");
        CollectionAssert.Contains(events.Info, "Proxy CONNECT aborted due to timeout");
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenMaxTimePassesBeforeTheReplyComes_FailsWithExit28sLine()
    {
        var (result, events) = await EndedByLimitAsync(new CapsuleQuicProxyConnection(string.Empty, null) { StaysSilent = true }, isMaxTime: true);

        AssertTunnelFailure(result, events, CurlExitCode.OperationTimedOut, "Connection timed out after 3000 milliseconds");
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionReset, true, "Recv failure: Connection was reset")]
    [DataRow(SocketError.ConnectionAborted, true, "Recv failure: Connection was aborted")]
    public async Task ConnectMultiplexedAsync_WhenAReadOfTheTunnelFails_FailsWithTheSocketErrorsWords(SocketError error, bool matchesSchannelBuild, string message)
    {
        var broken = new IOException("Unable to read data from the transport connection: gone.", new SocketException((int)error));

        await AssertBrokenTunnelAsync(broken, matchesSchannelBuild, message);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenAReadOfTheTunnelFailsOffWindows_FailsWithTheSystemsWordsAlone()
    {
        // curl: (56) Recv failure: Connection reset by peer
        var reset = new SocketException((int)SocketError.ConnectionReset);

        await AssertBrokenTunnelAsync(new IOException("Unable to read data from the transport connection: gone.", reset), matchesSchannelBuild: false, "Recv failure: " + reset.Message);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheProxysTlsEndsWithoutCloseNotify_FailsWithTheTlsLibrarysWords() =>
        await AssertBrokenTunnelAsync(new MissingCloseNotifyException("Unexpected TLS EOF (missing close_notify)"), false, "Unexpected TLS EOF (missing close_notify)");

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenAnHttp2ProxyResetsTheTunnelsStream_FailsWithTheResetsWords() =>
        await AssertBrokenTunnelAsync(new HttpProxyTunnelEndedException("HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)"), true, "HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)");

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenAReadOfTheTunnelFailsWithoutASocketError_FailsWithExit56sWords() =>
        await AssertBrokenTunnelAsync(new IOException("gone"), true, "Failure when receiving data from the peer");

    private async Task AssertBrokenTunnelAsync(IOException broken, bool matchesSchannelBuild, string message)
    {
        var time = new ManualTimeProvider();
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(TunnelProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection(Encoding.Latin1.GetBytes(UpgradeReply)) { ExceptionAfterScript = broken } },
            new FakeTlsProvider(),
            time,
            proxyTunnelOptions: HttpProxyTunnelOptions.Default,
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), matchesSchannelBuild, time, Curl.Tls.SystemTlsRandomSource.Instance));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);

        AssertTunnelFailure(result, events, CurlExitCode.RecvError, message);
    }

    // The connect through the silent proxy, its limit of three seconds passed: --connect-timeout, or -m.
    private async Task<(MultiplexedConnectResult Result, RecordingTransferEvents Events)> EndedByLimitAsync(CapsuleQuicProxyConnection proxy, bool isMaxTime)
    {
        var time = new ManualTimeProvider();
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(TunnelProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => proxy },
            new FakeTlsProvider(),
            time,
            proxyTunnelOptions: HttpProxyTunnelOptions.Default,
            connectTimeout: TimeSpan.FromSeconds(3),
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), true, time, Curl.Tls.SystemTlsRandomSource.Instance))
        {
            IsConnectLimitMaxTime = isMaxTime,
        };

        var connecting = ConnectMultiplexedAsync(connector, TunnelTarget(events), writesErrorMessage: false);
        await proxy.Waiting.Task;
        time.Advance(3000);
        return (await connecting, events);
    }
}

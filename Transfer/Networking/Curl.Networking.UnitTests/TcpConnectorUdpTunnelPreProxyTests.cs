using System.Net;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A UDP tunnel's way to its proxy (BL-7107, ADR-1720): behind a pre-proxy a CONNECT-UDP tunnel dials the pre-proxy only and
/// asks it for the HTTP or HTTPS proxy, HTTP/3 is refused there as curl 8.24.0 refuses it, and a SOCKS proxy behind a Unix
/// domain socket is dialled at that socket.
/// </summary>
[TestClass]
public sealed class TcpConnectorUdpTunnelPreProxyTests
{
    private const string UpgradeReply = "HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: connect-udp\r\nCapsule-Protocol: ?1\r\n\r\n";

    private static readonly IPAddress PreProxyAddress = IPAddress.Parse("192.0.2.20");

    private static readonly ProxyEndpoint PreProxy = new(ProxyKind.Socks5Hostname, "socks.example", 1080, null);

    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "proxy.example", 3128, null);

    // The greeting (no authentication or GSS-API), then CONNECT to proxy.example:3128 by name.
    private static readonly byte[] SocksRequestForTheHttpProxy =
        [5, 2, 0, 1, 5, 1, 0, 3, 13, .. "proxy.example"u8, 0x0C, 0x38];

    private static readonly byte[] SocksConnected = [5, 0, 5, 0, 0, 1, 0, 0, 0, 0, 0, 0];

    // The greeting's answer, then a UDP ASSOCIATE granted at an unspecified address, port 40000.
    private static readonly byte[] RelayAtAnyIPv4Address = [5, 0, 5, 0, 0, 1, 0, 0, 0, 0, 0x9C, 0x40];

    private static readonly byte[] RelayAtAnyIPv6Address = [5, 0, 5, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x9C, 0x40];

    [TestMethod]
    [DataRow(ProxyKind.Http, "1.1")]
    [DataRow(ProxyKind.Http10, "1.0")]
    public async Task OpenUdpTunnelAsync_HttpProxyBehindAPreProxy_DialsThePreProxyOnlyAndAsksItForTheHttpProxy(ProxyKind kind, string httpVersion)
    {
        var connection = new ScriptedConnection([.. SocksConnected, .. Encoding.Latin1.GetBytes(UpgradeReply)]);
        var dialer = new FakeTcpDialer { DialOutcome = _ => connection };
        var resolver = new FakeDnsResolver(PreProxyAddress);
        var events = new RecordingTransferEvents();

        var result = await Connector(dialer, resolver: resolver).OpenUdpTunnelAsync(Target(HttpProxy with { Kind = kind }, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var channel = result.Channel!;
        CollectionAssert.AreEqual(new[] { new IPEndPoint(PreProxyAddress, 1080) }, dialer.DialedEndPoints);
        CollectionAssert.AreEqual(new[] { "socks.example" }, resolver.ResolvedHosts);
        AssertSocksRequestThenConnectUdp(connection, httpVersion);
        CollectionAssert.Contains(events.Info, "Opened SOCKS connection from 127.0.0.1 port 50000 to proxy.example port 3128 (via 192.0.2.20 port 1080)");
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_HttpsProxyBehindAPreProxy_RunsTheProxysHandshakeInTheSocksTunnel()
    {
        var connection = new ScriptedConnection(SocksConnected);
        var tls = new FakeTlsProvider { FailureToReturn = ConnectResult.Failed(CurlExitCode.SslConnectError, "handshake failed") };

        var result = await Connector(new FakeTcpDialer { DialOutcome = _ => connection }, tlsProvider: tls).OpenUdpTunnelAsync(Target(HttpProxy with { Kind = ProxyKind.Https }), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        CollectionAssert.AreEqual(SocksRequestForTheHttpProxy, connection.Written);
        Assert.AreSame(connection, tls.ReceivedPlaintext);
        Assert.AreEqual("proxy.example", tls.ReceivedTargetHost);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_PreProxyThatRefusesTheHttpProxy_FailsAndDialsNothingElse()
    {
        var connection = new ScriptedConnection([5, 0, 5, 5, 0, 1, 0, 0, 0, 0, 0, 0]);
        var dialer = new FakeTcpDialer { DialOutcome = _ => connection };

        var result = await Connector(dialer).OpenUdpTunnelAsync(Target(HttpProxy), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("cannot complete SOCKS5 connection to proxy.example. (5)", result.ErrorMessage);
        Assert.IsTrue(connection.IsDisposed);
        Assert.HasCount(1, dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_PreProxyThatDoesNotAnswer_FailsNamingTheHttpProxyAndThePreProxy()
    {
        var dialer = new FakeTcpDialer();

        var result = await Connector(dialer).OpenUdpTunnelAsync(Target(HttpProxy), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to proxy.example:3128 over proxy socks.example after 0 ms: Could not connect to server", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(PreProxyAddress, 1080) }, dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_PreProxyThatDoesNotResolve_FailsWithExit5NamingIt()
    {
        var dialer = new FakeTcpDialer();

        var result = await Connector(dialer, resolver: new FakeDnsResolver()).OpenUdpTunnelAsync(Target(HttpProxy), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("Could not resolve proxy: socks.example", result.ErrorMessage);
        Assert.IsEmpty(dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_PreProxyBehindAUnixSocket_DialsTheSocketAndPutsTheChannelOnThisMachine()
    {
        var connection = new ScriptedConnection([.. SocksConnected, .. Encoding.Latin1.GetBytes(UpgradeReply)]);
        var dialer = new FakeTcpDialer { UnixSocketDialOutcome = _ => connection };
        var resolver = new FakeDnsResolver(PreProxyAddress);

        var result = await Connector(dialer, OverUnixSocket(PreProxy), resolver).OpenUdpTunnelAsync(Target(HttpProxy), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var channel = result.Channel!;
        AssertDialledOnlyTheUnixSocket(dialer, resolver);
        AssertSocksRequestThenConnectUdp(connection, "1.1");
        Assert.AreEqual(new IPEndPoint(IPAddress.Loopback, 1080), channel.ServerEndPoint);
    }

    [TestMethod]
    [DataRow(false, "127.0.0.1")]
    [DataRow(true, "::1")]
    public async Task OpenUdpTunnelAsync_Socks5ProxyBehindAUnixSocket_DialsTheSocketAndReachesAnUnspecifiedRelayOnThisMachine(bool isIPv6, string relayAddress)
    {
        var control = new ScriptedConnection(isIPv6 ? RelayAtAnyIPv6Address : RelayAtAnyIPv4Address);
        var dialer = new FakeTcpDialer { UnixSocketDialOutcome = _ => control };
        var resolver = new FakeDnsResolver(PreProxyAddress);

        var result = await Connector(dialer, resolver: resolver).OpenUdpTunnelAsync(Target(OverUnixSocket(PreProxy)), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var channel = result.Channel!;
        AssertDialledOnlyTheUnixSocket(dialer, resolver);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse(relayAddress), 40000), channel.ServerEndPoint);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_HttpProxyBehindAPreProxy_IsRefusedBeforeAnythingIsDialled()
    {
        // curl 8.24.0 --http3-only --preproxy socks5h://127.0.0.1:<p> -x http://127.0.0.1:<q> https://quic.test/ -v:
        // "* HTTP/3 is not supported over a SOCKS proxy", then curl: (3) with the same text, and no connection (ADR-1720).
        const string refusal = "HTTP/3 is not supported over a SOCKS proxy";
        var dialer = new FakeTcpDialer();
        var resolver = new FakeDnsResolver(PreProxyAddress);
        var events = new RecordingTransferEvents();

        var result = await Connector(dialer, resolver: resolver).ConnectMultiplexedAsync(Target(HttpProxy, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(refusal, result.ErrorMessage);
        Assert.IsTrue(result.IsRefusedBeforeOpening);
        CollectionAssert.AreEqual(new[] { refusal }, events.Info);
        Assert.IsEmpty(dialer.DialedEndPoints);
        Assert.IsEmpty(resolver.ResolvedHosts);
    }

    private static void AssertSocksRequestThenConnectUdp(ScriptedConnection connection, string httpVersion)
    {
        byte[] written = [.. connection.Written];
        CollectionAssert.AreEqual(SocksRequestForTheHttpProxy, written[..SocksRequestForTheHttpProxy.Length]);
        StringAssert.StartsWith(
            Encoding.Latin1.GetString(written[SocksRequestForTheHttpProxy.Length..]),
            $"GET http://proxy.example:3128/.well-known/masque/udp/coap.test/5683/ HTTP/{httpVersion}\r\nHost: proxy.example:3128\r\n");
    }

    private static void AssertDialledOnlyTheUnixSocket(FakeTcpDialer dialer, FakeDnsResolver resolver)
    {
        Assert.AreEqual("/run/socks.sock", dialer.DialedUnixSockets.Single().Path);
        Assert.IsEmpty(dialer.DialedEndPoints);
        Assert.IsEmpty(resolver.ResolvedHosts);
    }

    private static ProxyEndpoint OverUnixSocket(ProxyEndpoint proxy) =>
        new(proxy.Kind, "localhost", proxy.Port, proxy.Credential) { UnixSocketPath = "/run/socks.sock" };

    private static ConnectTarget Target(ProxyEndpoint proxy, RecordingTransferEvents? events = null) =>
        new("coap.test", 5683, UseTls: false) { Proxy = proxy, Events = events ?? new RecordingTransferEvents() };

    private static TcpConnector Connector(FakeTcpDialer dialer, ProxyEndpoint? preProxy = null, FakeDnsResolver? resolver = null, FakeTlsProvider? tlsProvider = null)
    {
        var time = new ManualTimeProvider();
        return new(
            resolver ?? new FakeDnsResolver(PreProxyAddress),
            dialer,
            tlsProvider ?? new FakeTlsProvider(),
            time,
            preProxy: preProxy ?? PreProxy,
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), true, time, SystemTlsRandomSource.Instance))
        {
            OpenSocks5RelayChannel = relay => new ScriptedRelayDatagramChannel(relay),
        };
    }
}

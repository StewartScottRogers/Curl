using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The server and route <see cref="TcpConnector" /> tells the TLS provider a session belongs to (BL-7247, ADR-1877):
/// the URL's scheme, host and port, never the proxy's or a dialled one, and each proxy or Unix domain socket on the way.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private static readonly ConnectTarget PooledHttpsOrigin = new("Example.com", 8443, UseTls: true) { PoolScheme = "HTTPS" };

    private static readonly ProxyEndpoint NamedHttpProxy = new(ProxyKind.Http, "Proxy.example", 3128, null);

    [TestMethod]
    public async Task ConnectAsync_ToAnHttpsOrigin_NamesItsSchemeHostAndPortAsTheSessionPeer()
    {
        var tls = new FakeTlsProvider();
        var connector = CreateConnector(new FakeDnsResolver(Loopback), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, tls);

        var result = await ConnectLoggedAsync(connector, PooledHttpsOrigin);

        var expected = new TlsSessionPeer("https", "Example.com", 8443);
        Diagnostics.Assert("session peer", expected, tls.ReceivedSessionPeers.Single());
        Assert.AreEqual(expected, tls.ReceivedSessionPeers.Single());
        Assert.AreEqual(expected, result.TlsSessionPeer);
    }

    [TestMethod]
    public async Task ConnectAsync_InPlaintext_GivesThePeerOnItsResultForAStartTlsUpgrade()
    {
        var connector = CreateConnector(new FakeDnsResolver(Loopback), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, new FakeTlsProvider());

        var pooled = await ConnectLoggedAsync(connector, new ConnectTarget("mail.example", 143, UseTls: false) { PoolScheme = "imap" });
        var unpooled = await ConnectLoggedAsync(connector, new ConnectTarget("mail.example", 143, UseTls: false));

        Assert.AreEqual(new TlsSessionPeer("imap", "mail.example", 143), pooled.TlsSessionPeer);
        Assert.AreEqual(new TlsSessionPeer("tls", "mail.example", 143), unpooled.TlsSessionPeer);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAnHttpProxyTunnel_NamesTheOriginsPortAndTheProxyAsTheRoute()
    {
        var tls = new FakeTlsProvider();
        var connector = CreateConnector(
            new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply)) }, tls);

        var result = await ConnectLoggedAsync(connector, PooledHttpsOrigin with { Proxy = NamedHttpProxy });

        var expected = new TlsSessionPeer("https", "Example.com", 8443, "Http proxy.example:3128");
        Assert.AreEqual(expected, tls.ReceivedSessionPeers.Single());
        Assert.AreEqual(expected, result.TlsSessionPeer);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAnHttpsProxyTunnel_NamesTheProxyForItsHandshakeAndTheOriginForItsOwn()
    {
        var tls = new FakeTlsProvider { ConnectionToReturn = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply)) };
        var connector = CreateConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) }, tls);

        await ConnectLoggedAsync(connector, PooledHttpsOrigin with { Proxy = HttpsProxy });

        CollectionAssert.AreEqual(
            new[] { new TlsSessionPeer("https-proxy", "localhost", 18405), new TlsSessionPeer("https", "Example.com", 8443, "Https localhost:18405") },
            tls.ReceivedSessionPeers);
    }

    [TestMethod]
    public async Task ConnectAsync_ToAForwardHttpsProxy_NamesTheProxyApartFromAnHttpsOrigin()
    {
        var tls = new FakeTlsProvider();
        var connector = CreateConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, tls);

        await ConnectLoggedAsync(connector, PooledHttpsOrigin with { IsForwardProxy = true });

        Assert.AreEqual(new TlsSessionPeer("https-proxy", "Example.com", 8443), tls.ReceivedSessionPeers.Single());
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAPreProxy_NamesItInTheRouteBeforeTheProxy()
    {
        var tls = new FakeTlsProvider();
        var (connector, _) = CreatePreProxyConnector(
            new ScriptedConnection([.. Socks5NoAuthentication, .. Socks5Succeeded, .. Encoding.Latin1.GetBytes(EstablishedReply)]), tls);

        await ConnectLoggedAsync(connector, PooledHttpsOrigin with { Proxy = new ProxyEndpoint(ProxyKind.Http, "10.0.0.1", 3128, null) });

        Assert.AreEqual("Socks5 socks.example:1080 Http 10.0.0.1:3128", tls.ReceivedSessionPeers.Single()!.Route);
    }

    [TestMethod]
    public async Task ConnectAsync_WithAUnixSocket_NamesItsPathAsTheRoute()
    {
        var tls = new FakeTlsProvider();
        var dialer = new FakeTcpDialer { UnixSocketDialOutcome = _ => new FakeConnection() };
        var connector = CreateUnixSocketConnector(new FakeDnsResolver(), dialer, tls, new UnixSocketAddress("/run/app.sock", IsAbstract: false));

        await ConnectLoggedAsync(connector, PooledHttpsOrigin);

        Assert.AreEqual(new TlsSessionPeer("https", "Example.com", 8443, "/run/app.sock"), tls.ReceivedSessionPeers.Single());
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughASocksProxyOnAUnixSocket_NamesItsPathInTheRoute()
    {
        var tls = new FakeTlsProvider();
        var dialer = new FakeTcpDialer { UnixSocketDialOutcome = _ => new ScriptedConnection([.. Socks5NoAuthentication, .. Socks5Succeeded]) };
        var connector = CreateConnector(new FakeDnsResolver(), dialer, tls);

        await ConnectLoggedAsync(connector, PooledHttpsOrigin with { Proxy = new ProxyEndpoint(ProxyKind.Socks5Hostname, "localhost", 1080, null) { UnixSocketPath = "/run/socks" } });

        StringAssert.EndsWith(tls.ReceivedSessionPeers.Single()!.Route, "Socks5Hostname /run/socks");
    }

    [TestMethod]
    [DataRow(true, "other.example:9443")]
    [DataRow(false, "localhost:18443")]
    public async Task ConnectAsync_DiallingAnotherHost_NamesItAsDialledInstead(bool isMapped, string expected)
    {
        var tls = new FakeTlsProvider();
        var connector = new TcpConnector(
            new FakeDnsResolver(Loopback),
            new FakeTcpDialer { DialOutcome = _ => new FakeConnection() },
            tls,
            new ManualTimeProvider(),
            connectToMappings: isMapped ? new ConnectToMappings(["example.com:8443:Other.example:9443"]) : null);

        await ConnectLoggedAsync(connector, PooledHttpsOrigin with { AltSvcRoute = RouteToAlternative });

        Assert.AreEqual(new TlsSessionPeer("https", "Example.com", 8443, DialledInstead: expected), tls.ReceivedSessionPeers.Single());
    }
}

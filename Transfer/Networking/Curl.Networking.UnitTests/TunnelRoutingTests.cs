using Curl.Protocol.Abstractions;

namespace Curl.Networking;

[TestClass]
public sealed class TunnelRoutingTests
{
    private static readonly TunnelRouting Routing = new(["other.example:8080:192.0.2.7,192.0.2.8"], ["target.example:80:other.example:8080"]);

    [TestMethod]
    public void Routed_MappedOriginWithAResolveEntry_GivesTheEntrysAddressAndKeepsTheTlsName()
    {
        ConnectTarget routed = Routing.Routed(new ConnectTarget("target.example", 80, UseTls: true));

        Assert.AreEqual(("192.0.2.7", 8080, "target.example"), (routed.Host, routed.Port, routed.TlsServerName));
    }

    [TestMethod]
    public void Routed_ForwardProxy_IsNotMapped()
    {
        ConnectTarget routed = Routing.Routed(new ConnectTarget("target.example", 80, UseTls: false) { IsForwardProxy = true, TlsServerName = "name.example" });

        Assert.AreEqual(("target.example", 80, "name.example"), (routed.Host, routed.Port, routed.TlsServerName));
    }

    [TestMethod]
    public void Routed_WithNeitherOption_KeepsTheTarget()
    {
        ConnectTarget routed = TunnelRouting.None.Routed(new ConnectTarget("target.example", 80, UseTls: false));

        Assert.AreEqual(("target.example", 80), (routed.Host, routed.Port));
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5, "192.0.2.1")]
    [DataRow(ProxyKind.Socks4, "[2001:db8::1]")]
    [DataRow(ProxyKind.Socks4a, "target.example")]
    [DataRow(ProxyKind.Socks5Hostname, "target.example")]
    [DataRow(ProxyKind.Http, "target.example")]
    [DataRow(ProxyKind.Https, "target.example")]
    public void ProxyRefusal_ProxyReachedThroughTheTunnel_IsNull(ProxyKind kind, string host) =>
        Assert.IsNull(TunnelRouting.ProxyRefusal("--x", new ConnectTarget(host, 80, UseTls: false), new ProxyEndpoint(kind, "proxy.example", 1080, null)));
}

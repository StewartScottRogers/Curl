using System.Net;

namespace Curl.Extension.Abstractions.Connection;

/// <summary>An extension's own endpoint is reached through the transfer's proxy as curl's own requests are (EXT-202, ADR-1621).</summary>
[TestClass]
public sealed class ProxiedEndpointRouteTests
{
    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "proxy.test", 3128, null);

    [TestMethod]
    public void For_NoProxy_ConnectsToTheEndpointDirectlyCheckingItsCertificate()
    {
        var route = ProxiedEndpointRoute.For(new Uri("https://tok.example/token?x=1"), null, null);

        Assert.AreEqual(new ConnectTarget("tok.example", 443, true) { IgnoresInsecure = true }, route.Target);
        Assert.AreEqual("/token?x=1", route.RequestTarget);
        Assert.IsNull(route.ProxyAuthorization);
    }

    [TestMethod]
    public void For_AHostTheNoProxyListExempts_ConnectsDirectly()
    {
        var route = ProxiedEndpointRoute.For(new Uri("http://tok.example/token"), HttpProxy, "example");

        Assert.IsNull(route.Target.Proxy);
        Assert.AreEqual("tok.example", route.Target.Host);
        Assert.AreEqual("/token", route.RequestTarget);
    }

    [TestMethod]
    public void For_AnHttpsEndpointThroughAnHttpProxy_TunnelsThroughIt()
    {
        var route = ProxiedEndpointRoute.For(new Uri("https://tok.example/token"), HttpProxy, "other.test");

        Assert.AreEqual(new ConnectTarget("tok.example", 443, true) { IgnoresInsecure = true, Proxy = HttpProxy }, route.Target);
        Assert.AreEqual("/token", route.RequestTarget);
        Assert.IsNull(route.ProxyAuthorization);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks4a)]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public void For_AnHttpEndpointThroughASocksProxy_TunnelsThroughIt(ProxyKind kind)
    {
        var proxy = HttpProxy with { Kind = kind };

        var route = ProxiedEndpointRoute.For(new Uri("http://otel.example:4318/v1/traces"), proxy, null);

        Assert.AreEqual(proxy, route.Target.Proxy);
        Assert.AreEqual("otel.example", route.Target.Host);
        Assert.AreEqual("/v1/traces", route.RequestTarget);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http, false)]
    [DataRow(ProxyKind.Http10, false)]
    [DataRow(ProxyKind.Https, true)]
    public void For_AnHttpEndpointThroughAnHttpOrHttpsProxy_ForwardsToTheProxyInAbsoluteForm(ProxyKind kind, bool proxyUsesTls)
    {
        var proxy = HttpProxy with { Kind = kind };

        var route = ProxiedEndpointRoute.For(new Uri("http://otel.example:4318/v1/traces"), proxy, null);

        Assert.AreEqual(new ConnectTarget("proxy.test", 3128, proxyUsesTls) { IsForwardProxy = true, ForwardProxy = proxy }, route.Target);
        Assert.AreEqual("http://otel.example:4318/v1/traces", route.RequestTarget);
        Assert.IsNull(route.ProxyAuthorization);
    }

    [TestMethod]
    public void For_AForwardingProxyWithACredential_GivesBasicProxyAuthorization()
    {
        var proxy = HttpProxy with { Credential = new NetworkCredential("user", "pässword") };

        var route = ProxiedEndpointRoute.For(new Uri("http://otel.example/v1/traces"), proxy, null);

        Assert.AreEqual("Basic dXNlcjpww6Rzc3dvcmQ=", route.ProxyAuthorization);
    }

    [TestMethod]
    public void For_NullEndpoint_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => ProxiedEndpointRoute.For(null!, null, null));
}

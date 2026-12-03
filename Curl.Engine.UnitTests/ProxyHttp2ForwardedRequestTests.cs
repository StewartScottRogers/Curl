using Curl.Api.Options.Proxy;

namespace Curl.Engine;

/// <summary>
/// STD-257 (BL-6217): <c>--proxy-http2</c> reaches the HTTP handler's options, so a request forwarded to an
/// HTTPS proxy is offered <c>h2</c> and not only the CONNECT tunnel.
/// </summary>
[TestClass]
public sealed class ProxyHttp2ForwardedRequestTests
{
    [TestMethod]
    [DataRow(ProxyType.Https2, true)]
    [DataRow(ProxyType.Http, false)]
    [DataRow(ProxyType.Https, false)]
    [DataRow(ProxyType.Socks5, false)]
    public void ProxyHttp2Of_ProxyType_IsTrueOnlyForTheHttp2Type(ProxyType type, bool expected)
    {
        bool asked = TransferContextFactory.ProxyHttp2Of(new EasyProxyOptions { ProxyType = type });

        Assert.AreEqual(expected, asked);
    }
}

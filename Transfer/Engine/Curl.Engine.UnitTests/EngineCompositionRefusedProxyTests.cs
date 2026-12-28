using System.Net;
using Curl.Api.Options.Proxy;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins what <c>-v</c> writes before a proxy is refused: the <c>Uses proxy env variable</c> line when the environment
/// gave it, then curl's reason, which it does not write for a name IDNA cannot convert (curl 8.24.0 on Windows and
/// Linux, BL-7407); and that a pre-proxy is dialled by its Punycode name (BL-7406).
/// </summary>
[TestClass]
public sealed class EngineCompositionRefusedProxyTests
{
    private static readonly CurlUrl Url = CurlUrl.Parse("http://a.example/");

    [TestMethod]
    [DataRow("http://b℀é.example:18111", new[] { "Uses proxy env variable http_proxy == 'http://b℀é.example:18111'" })]
    [DataRow("http://a b:1", new[] { "Uses proxy env variable http_proxy == 'http://a b:1'", "Unsupported proxy syntax in 'http://a b:1': Bad hostname" })]
    [DataRow("foo://x:1", new[] { "Uses proxy env variable http_proxy == 'foo://x:1'", "Unsupported proxy scheme for 'foo://x:1'" })]
    public void ReportRefusedProxy_TextFromTheEnvironment_NamesTheVariableFirst(string proxyText, string[] expected)
    {
        ProxySelector selector = new(name => name == "http_proxy" ? proxyText : name == "LC_ALL" ? "C.UTF-8" : null);

        CollectionAssert.AreEqual(expected, Report(selector, new EasyProxyOptions(), proxyUser: null));
    }

    [TestMethod]
    public void ReportRefusedProxy_TextFromTheOption_WritesOnlyTheReason()
    {
        ProxySelector selector = new(_ => "http://env.example:1");

        List<string> lines = Report(selector, new EasyProxyOptions { Proxy = "http://x:99999" }, proxyUser: null);

        CollectionAssert.AreEqual(new[] { "Unsupported proxy syntax in 'http://x:99999': Port number was not a decimal number between 0 and 65535" }, lines);
    }

    [TestMethod]
    public void ReportRefusedProxy_ProxyUserHoldsANulByte_WritesNothing()
    {
        ProxySelector selector = new(name => name == "http_proxy" ? "http://p.example:1" : null);

        Assert.IsEmpty(Report(selector, new EasyProxyOptions(), new NetworkCredential("a%00b", "p")));
    }

    [TestMethod]
    [DataRow("socks5://bücher.example:18111", "xn--bcher-kva.example")]
    [DataRow("socks5://b℀é.example:18111", "b℀é.example")]
    [DataRow("socks5://pre.example:18111", "pre.example")]
    public void PreProxyOf_Name_IsItsPunycodeWhenItHasOne(string preProxyText, string expectedHost) =>
        Assert.AreEqual(expectedHost, EngineComposition.PreProxyOf(new EasyProxyOptions { PreProxy = preProxyText })?.Host);

    private static List<string> Report(ProxySelector selector, EasyProxyOptions options, NetworkCredential? proxyUser)
    {
        List<string> lines = [];
        Assert.IsFalse(TransferProxySelection.TrySelect(selector, options, false, proxyUser, Url, out _, out TransferResult? failure));

        EngineComposition.ReportRefusedProxy(selector, options, Url.Scheme, failure, lines.Add);

        return lines;
    }
}

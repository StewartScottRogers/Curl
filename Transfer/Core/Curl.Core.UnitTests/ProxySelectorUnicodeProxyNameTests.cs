using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Core;

/// <summary>
/// A proxy name that is not ASCII, off Windows without a UTF-8 locale, is refused with exit 3: measured
/// with curl 8.24.0 built from its release source on Debian, with no locale set, for <c>-x</c> with every
/// proxy scheme, <c>--preproxy</c> and <c>http_proxy</c> (BL-7387). Windows and a UTF-8 locale take the name in
/// Punycode, which curl resolves and names in its connect lines (curl 8.24.0 on Linux and the
/// Schannel build of curl 8.24.0 on Windows, BL-7406).
/// </summary>
[TestClass]
public sealed class ProxySelectorUnicodeProxyNameTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("http://bücher.example:18111")]
    [DataRow("socks5h://bücher.example:18111")]
    [DataRow("socks4://bücher.example:18111")]
    [DataRow("https://bücher.example:18111")]
    [DataRow("u:p@b%C3%BCcher.example:18111")]
    public void TrySelect_UnicodeProxyNameOffWindowsWithoutUtf8Locale_FailsWithExit3(string proxyText)
    {
        TransferResult? failure = Select(proxyText, isWindows: false, locale: null, out ProxyEndpoint? proxy);

        Assert.IsNull(proxy);
        Assert.AreEqual(CurlExitCode.UrlMalformat, failure?.ExitCode);
        Assert.AreEqual("URL using bad/illegal format or missing URL", failure?.ErrorMessage);
    }

    [TestMethod]
    [DataRow("http://bücher.example:18111", false, "C.UTF-8")]
    [DataRow("http://bücher.example:18111", true, null)]
    [DataRow("http://proxy.example:18111", false, null)]
    public void TrySelect_ProxyNameTheLocaleCanRead_UsesTheProxy(string proxyText, bool isWindows, string? locale)
    {
        TransferResult? failure = Select(proxyText, isWindows, locale, out ProxyEndpoint? proxy);

        Assert.IsNull(failure);
        Assert.AreEqual(18111, proxy?.Port);
    }

    [TestMethod]
    [DataRow("http://bücher.example:18111", false, "xn--bcher-kva.example")]
    [DataRow("socks5h://BÜCHER.example:18111", false, "xn--bcher-kva.example")]
    [DataRow("http://b%C3%BCcher.example:18111", false, "xn--bcher-kva.example")]
    [DataRow("http://bücher.example:18111", true, "xn--bcher-kva.example")]
    [DataRow("http://Proxy.example:18111", false, "Proxy.example")]
    public void TrySelect_UnicodeProxyNameTheLocaleCanRead_IsNamedInPunycode(string proxyText, bool isWindows, string expectedHost)
    {
        Select(proxyText, isWindows, locale: "C.UTF-8", out ProxyEndpoint? proxy);

        Assert.AreEqual(expectedHost, proxy?.Host);
    }

    [TestMethod]
    public void TrySelect_ProxyNameIdnaCannotConvert_FailsWithExit3()
    {
        // curl -x http://b℀é.example:18111 http://a.example/ -> curl: (3) URL using bad/illegal format or missing URL
        TransferResult? failure = Select("http://b℀é.example:18111", isWindows: false, locale: "C.UTF-8", out ProxyEndpoint? proxy);

        Assert.IsNull(proxy);
        Assert.AreEqual(CurlExitCode.UrlMalformat, failure?.ExitCode);
    }

    private TransferResult? Select(string proxyText, bool isWindows, string? locale, out ProxyEndpoint? proxy)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("proxy text", proxyText);
        diagnostics.Arrange("platform and locale", (isWindows, locale));
        var selector = new ProxySelector(name => name == "LC_ALL" ? locale : null) { IsWindows = isWindows };

        selector.TrySelect(CurlUrl.Parse("http://a.example/"), proxyText, noProxyOption: null, out proxy, out TransferResult? failure);

        diagnostics.Act("proxy and failure", (proxy, failure?.ExitCode));
        diagnostics.Assert("refused or used", "as curl 8.24.0", (proxy, failure?.ExitCode));
        return failure;
    }
}

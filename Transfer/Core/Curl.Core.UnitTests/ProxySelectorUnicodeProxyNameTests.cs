using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Core;

/// <summary>
/// A proxy name that is not ASCII, off Windows without a UTF-8 locale, is refused with exit 3: measured
/// with curl 8.24.0 built from its release source on Debian, with no locale set, for <c>-x</c> with every
/// proxy scheme, <c>--preproxy</c> and <c>http_proxy</c> (BL-7387). Windows and a UTF-8 locale take the name.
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

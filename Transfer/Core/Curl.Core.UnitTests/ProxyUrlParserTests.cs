using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Core;

/// <summary>
/// Pins how <see cref="ProxyUrlParser" /> reads proxy text, each case measured against
/// curl 8.21.0 on 2026-09-26 as <c>curl -sSv --connect-timeout 1 -x "&lt;text&gt;" http://a.test:2222/</c>,
/// reading the address in <c>Trying</c> or the <c>curl: (N)</c> line; credentials were read
/// from the <c>Proxy-Authorization</c> header a loopback listener on port 1111 received.
/// </summary>
[TestClass]
public sealed class ProxyUrlParserTests
{
    public TestContext TestContext { get; set; } = null!;

    // Upstream's parse_proxy (curl-8_22_0): a SOCKS proxy at localhost with a path other than /
    // is reached over the Unix domain socket that path names (tests 1467, 1468, 1470; BL-2955).
    [TestMethod]
    [DataRow("socks5h://localhost/some/path", ProxyKind.Http, "/some/path")]
    [DataRow("socks5://localhost/some/path", ProxyKind.Http, "/some/path")]
    [DataRow("socks4://LOCALHOST/some/path", ProxyKind.Http, "/some/path")]
    [DataRow("socks4a://localhost:1/s%20p?q#f", ProxyKind.Http, "/s p")]
    [DataRow("localhost/some/path", ProxyKind.Socks5, "/some/path")]
    [DataRow("localhost/some/path", ProxyKind.Socks5Hostname, "/some/path")]
    [DataRow("socks5h://localhost/", ProxyKind.Http, null)]
    [DataRow("socks5h://localhost", ProxyKind.Http, null)]
    [DataRow("socks5h://localhost?/x", ProxyKind.Http, null)]
    [DataRow("socks5h://127.0.0.1/some/path", ProxyKind.Http, null)]
    [DataRow("http://localhost/some/path", ProxyKind.Http, null)]
    [DataRow("localhost/some/path", ProxyKind.Http, null)]
    public void TryParse_SocksAtLocalhostWithAPath_IsReachedOverThatUnixSocket(string text, ProxyKind kindWithoutScheme, string? expectedPath)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text / kind without scheme", $"{text} / {kindWithoutScheme}");

        bool parsed = ProxyUrlParser.TryParse(text, kindWithoutScheme, out ProxyEndpoint? proxy, out _);
        diagnostics.Act("unix socket path", proxy?.UnixSocketPath ?? "(null)");

        diagnostics.Assert("unix socket path", expectedPath ?? "(null)", proxy?.UnixSocketPath ?? "(null)");
        Assert.IsTrue(parsed);
        Assert.AreEqual(expectedPath, proxy!.UnixSocketPath);
    }

    [TestMethod]
    [DataRow("127.0.0.1", ProxyKind.Http, "127.0.0.1", 1080)]
    [DataRow("http://127.0.0.1", ProxyKind.Http, "127.0.0.1", 1080)]
    [DataRow("https://127.0.0.1", ProxyKind.Https, "127.0.0.1", 443)]
    [DataRow("socks://127.0.0.1", ProxyKind.Socks4, "127.0.0.1", 1080)]
    [DataRow("SOCKS://127.0.0.1:1111", ProxyKind.Socks4, "127.0.0.1", 1111)]
    [DataRow("socks4://127.0.0.1", ProxyKind.Socks4, "127.0.0.1", 1080)]
    [DataRow("socks4a://127.0.0.1", ProxyKind.Socks4a, "127.0.0.1", 1080)]
    [DataRow("socks5://127.0.0.1", ProxyKind.Socks5, "127.0.0.1", 1080)]
    [DataRow("socks5h://127.0.0.1", ProxyKind.Socks5Hostname, "127.0.0.1", 1080)]
    [DataRow("HTTP://127.0.0.1:1111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("SOCKS5H://127.0.0.1:1111", ProxyKind.Socks5Hostname, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:1111/some/path", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:1111?q", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:1111#f", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:1111/", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:001111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.0.0.1:", ProxyKind.Http, "127.0.0.1", 1080)]
    [DataRow("http:/127.0.0.1:1111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http:///127.0.0.1:1111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("socks5:/127.0.0.1:1111", ProxyKind.Socks5, "127.0.0.1", 1111)]
    [DataRow("[::1]:1111", ProxyKind.Http, "::1", 1111)]
    [DataRow("[::1]", ProxyKind.Http, "::1", 1080)]
    [DataRow("http://[::1]", ProxyKind.Http, "::1", 1080)]
    [DataRow("http://127.0.0.1:0", ProxyKind.Http, "127.0.0.1", 0)]
    [DataRow("https://127.0.0.1:", ProxyKind.Https, "127.0.0.1", 443)]
    [DataRow("http://[::1]:", ProxyKind.Http, "::1", 1080)]
    [DataRow("http://[::1%25eth0]:1111", ProxyKind.Http, "::1", 1111)]
    [DataRow("http://a_b:1111", ProxyKind.Http, "a_b", 1111)]
    [DataRow("http://a~b:1111", ProxyKind.Http, "a~b", 1111)]
    [DataRow("http://a%7eb:1111", ProxyKind.Http, "a~b", 1111)]
    [DataRow("http://ex%41mple:1111", ProxyKind.Http, "exAmple", 1111)]
    [DataRow("http://@127.0.0.1:1111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("http://127.1:1111", ProxyKind.Http, "127.0.0.1", 1111)]
    [DataRow("socks5h://2130706433:1111", ProxyKind.Socks5Hostname, "127.0.0.1", 1111)]
    public void TryParse_MeasuredProxy_GivesKindHostAndPort(string text, ProxyKind kind, string host, int port)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", text);

        bool parsed = ProxyUrlParser.TryParse(text, out ProxyEndpoint? proxy, out TransferResult? failure);

        var expected = new ProxyEndpoint(kind, host, port, null);
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy", proxy);
        diagnostics.Act("failure", failure?.ToString() ?? "(null)");
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        Assert.IsNull(failure);
        diagnostics.Assert("proxy", expected, proxy);
        Assert.AreEqual(expected, proxy);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http, 1080)]
    [DataRow(ProxyKind.Http10, 1080)]
    [DataRow(ProxyKind.Https, 443)]
    [DataRow(ProxyKind.Socks4, 1080)]
    [DataRow(ProxyKind.Socks4a, 1080)]
    [DataRow(ProxyKind.Socks5, 1080)]
    [DataRow(ProxyKind.Socks5Hostname, 1080)]
    public void TryParse_NoSchemeWithAnOptionKind_IsThatKindOnItsDefaultPort(ProxyKind kind, int port)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", "127.0.0.1");
        diagnostics.Arrange("option kind", kind);

        bool parsed = ProxyUrlParser.TryParse("127.0.0.1", kind, out ProxyEndpoint? proxy, out TransferResult? failure);

        var expected = new ProxyEndpoint(kind, "127.0.0.1", port, null);
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy", proxy);
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        Assert.IsNull(failure);
        diagnostics.Assert("proxy", expected, proxy);
        Assert.AreEqual(expected, proxy);
    }

    [TestMethod]
    [DataRow("127.0.0.1", 8992, 8992)]
    [DataRow("http://127.0.0.1", 8992, 8992)]
    [DataRow("http://127.0.0.1:1111", 8992, 1111)]
    [DataRow("127.0.0.1", 0, 1080)]
    public void TryParse_PortWhenTextGivesNone_AppliesOnlyToTextWithNoPort(string text, int portWhenTextGivesNone, int expectedPort)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", text);
        diagnostics.Arrange("port when text gives none", portWhenTextGivesNone);

        bool parsed = ProxyUrlParser.TryParse(text, ProxyKind.Http, out ProxyEndpoint? proxy, out _, portWhenTextGivesNone);

        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy port", proxy?.Port);
        diagnostics.Assert("proxy port", expectedPort, proxy?.Port);
        Assert.IsTrue(parsed);
        Assert.AreEqual(expectedPort, proxy?.Port);
    }

    [TestMethod]
    public void TryParse_SchemeWithAnOptionKind_IsTheSchemesKind()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", "http://127.0.0.1:1111");
        diagnostics.Arrange("option kind", ProxyKind.Socks5);

        // Measured: --socks5 http://127.0.0.1:P speaks HTTP to the proxy.
        bool parsed = ProxyUrlParser.TryParse("http://127.0.0.1:1111", ProxyKind.Socks5, out ProxyEndpoint? proxy, out _);

        var expected = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 1111, null);
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy", proxy);
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        diagnostics.Assert("proxy", expected, proxy);
        Assert.AreEqual(expected, proxy);
    }

    [TestMethod]
    public void TryParse_NoSchemeWithAnOptionKindAndAPort_KeepsThePort()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", "127.0.0.1:1111");
        diagnostics.Arrange("option kind", ProxyKind.Socks4);

        bool parsed = ProxyUrlParser.TryParse("127.0.0.1:1111", ProxyKind.Socks4, out ProxyEndpoint? proxy, out _);

        var expected = new ProxyEndpoint(ProxyKind.Socks4, "127.0.0.1", 1111, null);
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy", proxy);
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        diagnostics.Assert("proxy", expected, proxy);
        Assert.AreEqual(expected, proxy);
    }

    [TestMethod]
    [DataRow("http://%41:%42@127.0.0.1:1111", "A", "B")]
    [DataRow("http://u@127.0.0.1:1111", "u", "")]
    [DataRow("http://u:@127.0.0.1:1111", "u", "")]
    [DataRow("http://%zz:p@127.0.0.1:1111", "%zz", "p")]
    [DataRow("http://u:p@[::1]:1111", "u", "p")]
    public void TryParse_UserInformation_IsTheDecodedCredential(string text, string user, string password)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", text);

        bool parsed = ProxyUrlParser.TryParse(text, out ProxyEndpoint? proxy, out _);

        diagnostics.Act("parsed", parsed);
        diagnostics.Act("user name", proxy?.Credential?.UserName);
        diagnostics.Act("password", proxy?.Credential?.Password);
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        diagnostics.Assert("user name", user, proxy!.Credential!.UserName);
        Assert.AreEqual(user, proxy!.Credential!.UserName);
        diagnostics.Assert("password", password, proxy!.Credential!.Password);
        Assert.AreEqual(password, proxy!.Credential!.Password);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:99999", ProxyUrlParser.BadPortReason)]
    [DataRow("http://127.0.0.1:65536", ProxyUrlParser.BadPortReason)]
    [DataRow("http://127.0.0.1:abc", ProxyUrlParser.BadPortReason)]
    [DataRow("http://127.0.0.1:-1", ProxyUrlParser.BadPortReason)]
    [DataRow("http://127.0.0.1:+1111", ProxyUrlParser.BadPortReason)]
    [DataRow("http://127.0.0.1:1111:2", ProxyUrlParser.BadPortReason)]
    [DataRow("http://1:2:3", ProxyUrlParser.BadPortReason)]
    [DataRow("https://127.0.0.1:abc", ProxyUrlParser.BadPortReason)]
    [DataRow("socks5://127.0.0.1:99999", ProxyUrlParser.BadPortReason)]
    [DataRow("localhost:abc", ProxyUrlParser.BadPortReason)]
    [DataRow("127.0.0.1:", ProxyUrlParser.BadPortReason)]
    [DataRow("[::1]:", ProxyUrlParser.BadPortReason)]
    [DataRow("http:127.0.0.1:1111", ProxyUrlParser.BadPortReason)]
    [DataRow("http:127.0.0.1", ProxyUrlParser.BadPortReason)]
    [DataRow("http:", ProxyUrlParser.BadPortReason)]
    [DataRow("foo:x", ProxyUrlParser.BadPortReason)]
    [DataRow("foo://a:abc", ProxyUrlParser.BadPortReason)]
    [DataRow("http://[::1]x", ProxyUrlParser.BadPortReason)]
    [DataRow("http://:abc", ProxyUrlParser.BadPortReason)]
    [DataRow("http://", ProxyUrlParser.NoHostReason)]
    [DataRow(":1111", ProxyUrlParser.NoHostReason)]
    [DataRow("http://u:p@:1", ProxyUrlParser.NoHostReason)]
    [DataRow("foo://", ProxyUrlParser.NoHostReason)]
    [DataRow("http://[::1", ProxyUrlParser.BadIPv6Reason)]
    [DataRow("http://[zz]:1111", ProxyUrlParser.BadIPv6Reason)]
    [DataRow("http://a b:1", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://127.0.0.1: 1111", ProxyUrlParser.BadPortReason)]
    [DataRow(" http://127.0.0.1:1111", ProxyUrlParser.BadPortReason)]
    [DataRow("http://a\tb:1", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a%00b:1", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a%7fb:1", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://ab:1\u007f", ProxyUrlParser.BadPortReason)]
    [DataRow("http://u ser@a:1", "Bad user")]
    [DataRow("http://u:p w@a:1", "Bad password")]
    [DataRow("http://a/b c", "Bad path")]
    [DataRow("http://a?q b", "Bad query")]
    [DataRow("http://a#q b", "Bad fragment")]
    [DataRow("http://a#q?b c", "Bad fragment")]
    [DataRow("http://a/b?q r#f", "Bad query")]
    [DataRow("http:////127.0.0.1:1111", ProxyUrlParser.SlashesReason)]
    [DataRow("foo:////x", ProxyUrlParser.SlashesReason)]
    [DataRow("a@b@127.0.0.1:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a<b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a*b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a%20b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a!b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a,b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a+b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a=b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a;b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a%zzb:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a%2fb:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a$b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a|b:1111", ProxyUrlParser.BadHostnameReason)]
    [DataRow("http://a{b:1111", ProxyUrlParser.BadHostnameReason)]
    public void TryParse_MeasuredSyntaxError_IsExit5WithCurlsReason(string text, string reason)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", text);
        diagnostics.Arrange("reason", reason);

        bool parsed = ProxyUrlParser.TryParse(text, out ProxyEndpoint? proxy, out TransferResult? failure);

        string expectedMessage = $"Unsupported proxy syntax in '{text}': {reason}";
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("proxy", proxy?.ToString() ?? "(null)");
        diagnostics.Act("exit code", failure?.ExitCode);
        diagnostics.Act("error message", failure?.ErrorMessage);
        diagnostics.Assert("parsed", false, parsed);
        Assert.IsFalse(parsed);
        Assert.IsNull(proxy);
        diagnostics.Assert("exit code", CurlExitCode.CouldntResolveProxy, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, failure!.ExitCode);
        diagnostics.Assert("error message", expectedMessage, failure!.ErrorMessage);
        Assert.AreEqual(expectedMessage, failure!.ErrorMessage);
    }

    [TestMethod]
    [DataRow("http://a%00@127.0.0.1:1")]
    [DataRow("http://a:b%00@127.0.0.1:1")]
    [DataRow("socks5://a%01b:c@127.0.0.1:1")]
    [DataRow("a:%1f@127.0.0.1:1")]
    public void TryParse_CredentialDecodingToAControlByte_IsExit3(string text)
    {
        bool parsed = ProxyUrlParser.TryParse(text, out ProxyEndpoint? proxy, out TransferResult? failure);

        Assert.IsFalse(parsed);
        Assert.IsNull(proxy);
        Assert.AreEqual(CurlExitCode.UrlMalformat, failure!.ExitCode);
        Assert.AreEqual("URL using bad/illegal format or missing URL", failure.ErrorMessage);
    }

    [TestMethod]
    [DataRow("http://a%00@", CurlExitCode.CouldntResolveProxy)]
    [DataRow("foo://a%00@h:1", CurlExitCode.CouldntConnect)]
    public void TryParse_ControlByteInTextRefusedAnyway_KeepsTheOtherRefusal(string text, CurlExitCode expected)
    {
        ProxyUrlParser.TryParse(text, out _, out TransferResult? failure);

        Assert.AreEqual(expected, failure!.ExitCode);
    }

    [TestMethod]
    public void TryParse_CredentialDecodingToASpace_IsKept()
    {
        Assert.IsTrue(ProxyUrlParser.TryParse("http://a%20:%7f@h:1", out ProxyEndpoint? proxy, out _));

        Assert.AreEqual("a ", proxy.Credential!.UserName);
    }

    [TestMethod]
    [DataRow("foo://127.0.0.1:1111")]
    [DataRow("FOO://x")]
    [DataRow("foo:/x")]
    public void TryParse_UnknownScheme_IsExit7(string text)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", text);

        bool parsed = ProxyUrlParser.TryParse(text, out _, out TransferResult? failure);

        string expectedMessage = $"Unsupported proxy scheme for '{text}'";
        diagnostics.Act("parsed", parsed);
        diagnostics.Act("exit code", failure?.ExitCode);
        diagnostics.Act("error message", failure?.ErrorMessage);
        diagnostics.Assert("parsed", false, parsed);
        Assert.IsFalse(parsed);
        diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, failure!.ExitCode);
        diagnostics.Assert("error message", expectedMessage, failure!.ErrorMessage);
        Assert.AreEqual(expectedMessage, failure!.ErrorMessage);
    }

    [TestMethod]
    public void TryParse_PortZero_KeepsPortZeroForTheConnectToFail()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", "socks5://localhost:0");

        bool parsed = ProxyUrlParser.TryParse("socks5://localhost:0", out ProxyEndpoint? proxy, out TransferResult? failure);

        diagnostics.Act("parsed", parsed);
        diagnostics.Act("port", proxy?.Port);
        diagnostics.Assert("parsed", true, parsed);
        Assert.IsTrue(parsed);
        Assert.IsNull(failure);
        Assert.AreEqual(0, proxy!.Port);
    }

    [TestMethod]
    public void TryParse_NullText_Throws()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("text", "(null)");

        ArgumentNullException exception = Assert.ThrowsExactly<ArgumentNullException>(() => ProxyUrlParser.TryParse(null!, out _, out _));

        diagnostics.Act("exception", exception.GetType().Name);
        diagnostics.Assert("exception", nameof(ArgumentNullException), exception.GetType().Name);
    }
}

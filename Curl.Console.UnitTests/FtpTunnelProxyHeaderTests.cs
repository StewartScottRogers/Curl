using System.Text;
using Curl.Core;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins which transfers' <c>CONNECT</c> requests carry the <c>--proxy-header</c> lines: an <c>http</c> or
/// <c>https</c> URL's do, and those of curl's other schemes do not, as curl sets none for them (ADR-1511).
/// Measured on 2026-11-29 with real curl (Schannel, Windows) against <c>Record-CurlExchange.ps1</c>, the
/// proxy answering <c>403</c> (BL-6154 Notes).
/// </summary>
[TestClass]
public sealed class FtpTunnelProxyHeaderTests
{
    private const string Forbidden = "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("ftp", 21)]
    [DataRow("ftps", 990)]
    [DataRow("gopher", 70)]
    [DataRow("smtp", 25)]
    [DataRow("imap", 143)]
    [DataRow("ws", 80)]
    public async Task RunAsync_TunnelledUrlOfACurlSchemeOtherThanHttp_SendsNoProxyHeaderInTheConnect(string scheme, int port)
    {
        ScriptedConnector proxy = new([Latin1(Forbidden)]);

        (int exitCode, string standardError) = await RunAsync(proxy, [], $"{scheme}://example.test/f");

        Assert.AreEqual((int)CurlExitCode.CouldntConnect, exitCode);
        Assert.AreEqual("curl: (7) CONNECT tunnel failed, response 403", standardError.TrimEnd());
        Assert.AreEqual(ConnectWithout(port), Encoding.Latin1.GetString(proxy.Written));
    }

    [TestMethod]
    [DataRow("http", 80)]
    [DataRow("https", 443)]
    public async Task RunAsync_TunnelledHttpOrHttpsUrl_SendsTheProxyHeaderInTheConnect(string scheme, int port)
    {
        ScriptedConnector proxy = new([Latin1(Forbidden)]);

        (int exitCode, _) = await RunAsync(proxy, [], $"{scheme}://example.test/f");

        Assert.AreEqual((int)CurlExitCode.CouldntConnect, exitCode);
        Assert.AreEqual(ConnectWith(port), Encoding.Latin1.GetString(proxy.Written));
    }

    [TestMethod]
    public async Task RunAsync_FtpUrlThenHttpUrlInOneOptionGroup_SendsTheProxyHeaderForTheHttpUrlAlone()
    {
        ScriptedConnector proxy = new([Latin1(Forbidden), Latin1(Forbidden)]);

        await RunAsync(proxy, ["ftp://example.test/f"], "http://example.test/f");

        Assert.AreEqual(ConnectWithout(21) + ConnectWith(80), Encoding.Latin1.GetString(proxy.Written));
    }

    [TestMethod]
    public async Task RunAsync_HttpUrlRedirectedToAnFtpUrl_SendsTheProxyHeaderInTheFtpConnectToo()
    {
        const string Redirect = "HTTP/1.1 200 OK\r\n\r\nHTTP/1.1 302 Found\r\nLocation: ftp://example.test/f\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        ScriptedConnector proxy = new([Latin1(Redirect), Latin1(Forbidden)]);

        (int exitCode, _) = await RunAsync(proxy, ["-L"], "http://example.test/f");

        Assert.AreEqual((int)CurlExitCode.CouldntConnect, exitCode);
        string sent = Encoding.Latin1.GetString(proxy.Written);
        StringAssert.StartsWith(sent, ConnectWith(80));
        StringAssert.EndsWith(sent, ConnectWith(21));
    }

    [TestMethod]
    [DataRow("ftp://example.test/f", true)]
    [DataRow("sftp://example.test/f", true)]
    [DataRow("http://example.test/f", false)]
    [DataRow("redis://example.test/f", false)]
    public void ProxyForTransferOf_Url_MarksTheProxyOnlyForCurlsSchemesOtherThanHttp(string url, bool expected)
    {
        ProxyEndpoint chosen = new(ProxyKind.Http, "127.0.0.1", 18154, null);

        ProxyEndpoint? proxy = ToolConnectHeaderRule.ProxyForTransferOf(CurlUrl.Parse(url), chosen);

        Assert.AreEqual(expected, proxy!.SendsNoCustomConnectHeaders);
    }

    [TestMethod]
    public void ProxyForTransferOf_NoProxy_ReturnsNone() =>
        Assert.IsNull(ToolConnectHeaderRule.ProxyForTransferOf(CurlUrl.Parse("ftp://example.test/f"), null));

    private static string ConnectWithout(int port) =>
        $"CONNECT example.test:{port} HTTP/1.1\r\nHost: example.test:{port}\r\nUser-Agent: curl/8.22.0\r\nProxy-Connection: Keep-Alive\r\n\r\n";

    private static string ConnectWith(int port) =>
        $"CONNECT example.test:{port} HTTP/1.1\r\nHost: example.test:{port}\r\nUser-Agent: curl/8.22.0\r\nProxy-Connection: Keep-Alive\r\nX-P: 2\r\n\r\n";

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private async Task<(int ExitCode, string StandardError)> RunAsync(ScriptedConnector proxy, string[] earlier, string url)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        string[] arguments = ["-sS", "-p", "--proxy-header", "X-P: 2", "-H", "X-A: 1", "-x", "http://127.0.0.1:18154", .. earlier, url];

        Diagnostics.ArrangeCommandLine(arguments);
        int exitCode = await CurlComposition
            .CreateRunner(
                standardOutput,
                standardError,
                standardInput,
                new ScriptedTcpDialer(proxy),
                new LoopbackDnsResolver(),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                readEnvironmentVariable: _ => null)
            .RunAsync(arguments);

        string error = Encoding.Latin1.GetString(standardError.ToArray());
        Diagnostics.ActRun(exitCode, Encoding.Latin1.GetString(standardOutput.ToArray()), error);
        return (exitCode, error);
    }
}

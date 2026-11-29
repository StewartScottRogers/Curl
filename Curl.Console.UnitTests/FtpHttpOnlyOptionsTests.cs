using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--http1.0</c>, <c>--proxy-header</c>, <c>--http0.9</c> and the value of <c>--aws-sigv4</c> are left
/// out for an <c>ftp</c> URL forwarded through an HTTP proxy, as curl sets none of them for it by the URL's scheme
/// (ADR-1506). Measured on 2026-11-29 with curl 8.23.0 (Schannel, Windows) against <c>Record-CurlExchange.ps1</c>
/// (BL-6150 Notes).
/// </summary>
[TestClass]
public sealed class FtpHttpOnlyOptionsTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok";

    private const string RequestStart = "GET ftp://example.test/f HTTP/1.1\r\nHost: example.test:21\r\nUser-Agent: curl/";

    private const string RequestEnd = "\r\nAccept: */*\r\nProxy-Connection: Keep-Alive\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(new[] { "--http1.0" }, DisplayName = "--http1.0")]
    [DataRow(new[] { "--proxy-header", "X-P: 2" }, DisplayName = "--proxy-header")]
    public async Task RunAsync_HttpOnlyOptionOnAForwardedFtpUrl_SendsTheRequestSentWithoutIt(string[] options)
    {
        ScriptedConnector proxy = new([Latin1(Ok)]);

        (int exitCode, string standardOutput, _) = await RunAsync(proxy, options, "ftp://example.test/f");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("ok", standardOutput);
        string sent = Encoding.Latin1.GetString(proxy.Written);
        StringAssert.StartsWith(sent, RequestStart);
        StringAssert.EndsWith(sent, RequestEnd);
        Assert.DoesNotContain("X-P", sent);
    }

    [TestMethod]
    public async Task RunAsync_Http09ReplyToAForwardedFtpUrlUnderHttp09_ExitsUnsupportedProtocol()
    {
        ScriptedConnector proxy = new([Latin1("junk\r\n")]);

        (int exitCode, string standardOutput, string standardError) =
            await RunAsync(proxy, ["--http0.9"], "ftp://example.test/f");

        Assert.AreEqual((int)CurlExitCode.UnsupportedProtocol, exitCode);
        Assert.IsEmpty(standardOutput);
        StringAssert.StartsWith(standardError, "curl: (1) Received HTTP/0.9 when not allowed");
    }

    [TestMethod]
    public async Task RunAsync_AwsSigV4WithAHostNamingNoRegionOnAForwardedFtpUrl_SendsNothingAndExitsUrlMalformed()
    {
        ScriptedConnector proxy = new([Latin1(Ok)]);

        (int exitCode, string standardOutput, string standardError) =
            await RunAsync(proxy, ["--aws-sigv4", "aws:amz:r:s", "-u", "a:b"], "ftp://example.test/f");

        Assert.AreEqual((int)CurlExitCode.UrlMalformat, exitCode);
        Assert.IsEmpty(standardOutput);
        Assert.IsEmpty(proxy.Written);
        StringAssert.StartsWith(standardError, "curl: (3) aws-sigv4: region missing in parameters and hostname");
    }

    [TestMethod]
    public async Task RunAsync_AwsSigV4OnAForwardedFtpUrl_SignsWithTheDefaultProviderAndTheHostNamesRegionAndService()
    {
        ScriptedConnector proxy = new([Latin1(Ok)]);

        (int exitCode, _, _) =
            await RunAsync(proxy, ["--aws-sigv4", "osc:osc2:r:s", "-u", "a:b"], "ftp://svc.reg1.example.test/f");

        Assert.AreEqual(0, exitCode);
        string sent = Encoding.Latin1.GetString(proxy.Written);
        Assert.Contains("\r\nAuthorization: AWS4-HMAC-SHA256 Credential=a/", sent);
        Assert.Contains("/reg1/svc/aws4_request, SignedHeaders=host;x-amz-date, Signature=", sent);
        Assert.Contains("\r\nX-Amz-Date: ", sent);
    }

    [TestMethod]
    [DataRow("ftp://example.test/f", true)]
    [DataRow("http://example.test/f", false)]
    public void TransferSettingsOf_Url_IgnoresHttpOnlyOptionsOnlyForFtp(string url, bool expected)
    {
        EngineTransferSettings settings = EasyOptionsFromCommandLine.TransferSettingsOf(CommandLineParser.Parse([url], _ => true).Options!, CurlUrl.Parse(url));

        Assert.AreEqual(expected, settings.IgnoresHttpOnlyOptions);
    }

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private async Task<(int ExitCode, string StandardOutput, string StandardError)> RunAsync(ScriptedConnector proxy, string[] options, string url)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        string[] arguments = ["-sS", .. options, "-x", "http://127.0.0.1:18642", url];

        Diagnostics.ArrangeCommandLine(arguments);
        int exitCode = await CurlComposition
            .CreateRunner(
                standardOutput,
                standardError,
                standardInput,
                proxy,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                new ProxySelector(_ => null))
            .RunAsync(arguments);

        string output = Encoding.Latin1.GetString(standardOutput.ToArray());
        string error = Encoding.Latin1.GetString(standardError.ToArray());
        Diagnostics.ActRun(exitCode, output, error);
        return (exitCode, output, error);
    }
}

using System.IO.Compression;
using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--compressed</c> and <c>--tr-encoding</c> ask for no encoding and decode none for an <c>ftp</c> URL
/// forwarded through an HTTP proxy, as curl sets neither option for it by the URL's scheme (ADR-1501). Measured on
/// 2026-11-29 with curl 8.22.0 (Schannel, Windows) against <c>Record-CurlExchange.ps1</c> (BL-6142 Notes).
/// </summary>
[TestClass]
public sealed class FtpCompressedTests
{
    private const string Request =
        "POST ftp://example.test/f HTTP/1.1\r\nHost: example.test:21\r\nUser-Agent: curl/";

    private const string RequestAfterUserAgent =
        "\r\nAccept: */*\r\nReferer: http://ref.test/\r\nProxy-Connection: Keep-Alive\r\nX-A: 1\r\n"
        + "Content-Length: 3\r\nContent-Type: application/x-www-form-urlencoded\r\n\r\na=1";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(new[] { "--compressed" }, DisplayName = "--compressed")]
    [DataRow(new[] { "--tr-encoding" }, DisplayName = "--tr-encoding")]
    public async Task RunAsync_EncodingAskedOfAForwardedFtpUrl_SendsNoneAndDecodesNoContent(string[] encodingArguments)
    {
        byte[] compressed = Gzip("hello");
        ScriptedConnector proxy = new(
            [[.. Latin1($"HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: {compressed.Length}\r\nConnection: close\r\n\r\n"), .. compressed]]);

        (int exitCode, byte[] standardOutput) = await RunAsync(proxy, encodingArguments);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(compressed, standardOutput);
        string sent = Encoding.Latin1.GetString(proxy.Written);
        StringAssert.StartsWith(sent, Request);
        StringAssert.EndsWith(sent, RequestAfterUserAgent);
    }

    [TestMethod]
    public async Task RunAsync_UnaskedGzipTransferCodingAnsweredToAForwardedFtpUrlUnderTrEncoding_ExitsBadContentEncoding()
    {
        ScriptedConnector proxy = new(
            [Latin1("HTTP/1.1 200 OK\r\nTransfer-Encoding: gzip, chunked\r\nConnection: close\r\n\r\n0\r\n\r\n")]);

        (int exitCode, byte[] standardOutput) = await RunAsync(proxy, ["--tr-encoding"]);

        Assert.AreEqual((int)CurlExitCode.BadContentEncoding, exitCode);
        Assert.IsEmpty(standardOutput);
    }

    [TestMethod]
    [DataRow("ftp://example.test/f", true)]
    [DataRow("http://example.test/f", false)]
    public void TransferSettingsOf_Url_IgnoresEncodingRequestsOnlyForFtp(string url, bool expected)
    {
        EngineTransferSettings settings = EasyOptionsFromCommandLine.TransferSettingsOf(CommandLineParser.Parse([url], _ => true).Options!, CurlUrl.Parse(url));

        Assert.AreEqual(expected, settings.IgnoresEncodingRequests);
    }

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private static byte[] Gzip(string text)
    {
        using MemoryStream compressed = new();
        using (GZipStream gzip = new(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            gzip.Write(Latin1(text));
        }

        return compressed.ToArray();
    }

    private async Task<(int ExitCode, byte[] StandardOutput)> RunAsync(ScriptedConnector proxy, string[] encodingArguments)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        string[] arguments =
        [
            "-s", .. encodingArguments, "-x", "http://127.0.0.1:18642", "-H", "X-A: 1", "-e", "http://ref.test/", "-d", "a=1",
            "ftp://example.test/f",
        ];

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

        byte[] output = standardOutput.ToArray();
        Diagnostics.ActRun(exitCode, Encoding.Latin1.GetString(output), Encoding.Latin1.GetString(standardError.ToArray()));
        return (exitCode, output);
    }
}

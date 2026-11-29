using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>-L</c> and <c>--follow</c> follow no redirect for an <c>ftp</c> URL forwarded through an HTTP proxy,
/// as curl sets <c>CURLOPT_FOLLOWLOCATION</c> by the URL's scheme (ADR-1500). Measured on 2026-11-28 with curl 8.22.0
/// (Schannel, Windows) against <c>Record-CurlExchange.ps1</c> (BL-6127 Notes).
/// </summary>
[TestClass]
public sealed class FtpFollowLocationTests
{
    private const string WriteOut = "|%{exitcode}|%{scheme}|%{url_effective}|%{response_code}|%{redirect_url}|%{num_redirects}";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(new[] { "-L" }, "http://example.test/g", DisplayName = "-L to an http URL")]
    [DataRow(new[] { "-L", "--proto-redir", "=http" }, "ftp://example.test/g", DisplayName = "-L to a URL --proto-redir refuses")]
    [DataRow(new[] { "-L", "--max-redirs", "0" }, "http://example.test/g", DisplayName = "-L past --max-redirs")]
    [DataRow(new[] { "--follow" }, "http://example.test/g", DisplayName = "--follow")]
    public async Task RunAsync_RedirectAnsweredToAForwardedFtpUrl_IsNotFollowed(string[] followArguments, string location)
    {
        ScriptedConnector proxy = new([Latin1(RedirectTo(location)), Latin1(Ok)]);

        (int exitCode, string standardOutput) = await RunAsync(proxy, followArguments, "ftp://example.test/f");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual($"BODY|0|http|ftp://example.test/f|302|{location}|0", standardOutput);
        Assert.HasCount(1, proxy.Targets);
    }

    [TestMethod]
    public async Task RunAsync_RedirectAnsweredToAnFtpHopOfAnHttpUrl_IsFollowed()
    {
        ScriptedConnector proxy = new(
            [Latin1(RedirectTo("ftp://example.test/f")), Latin1(RedirectTo("http://example.test/g")), Latin1(Ok)]);

        (int exitCode, string standardOutput) = await RunAsync(proxy, ["-L"], "http://example.test/start");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("OK|0|http|http://example.test/g|200||2", standardOutput);
        Assert.HasCount(3, proxy.Targets);
    }

    [TestMethod]
    [DataRow("ftp://example.test/f", true)]
    [DataRow("http://example.test/f", false)]
    public void TransferSettingsOf_Url_IgnoresFollowLocationOnlyForFtp(string url, bool expected)
    {
        EngineTransferSettings settings = EasyOptionsFromCommandLine.TransferSettingsOf(CommandLineParser.Parse([url], _ => true).Options!, CurlUrl.Parse(url));

        Assert.AreEqual(expected, settings.IgnoresFollowLocation);
    }

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK";

    private static string RedirectTo(string location) =>
        $"HTTP/1.1 302 Found\r\nLocation: {location}\r\nContent-Length: 4\r\nConnection: close\r\n\r\nBODY";

    private static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private async Task<(int ExitCode, string StandardOutput)> RunAsync(ScriptedConnector proxy, string[] followArguments, string url)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        string[] arguments = ["-s", .. followArguments, "-x", "http://127.0.0.1:18627", "-w", WriteOut, url];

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
        Diagnostics.ActRun(exitCode, output, Encoding.Latin1.GetString(standardError.ToArray()));
        return (exitCode, output);
    }
}

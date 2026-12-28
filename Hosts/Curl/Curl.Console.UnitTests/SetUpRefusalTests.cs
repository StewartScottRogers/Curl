using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Original.Protocol.Http;

namespace Curl.Console;

/// <summary>
/// Pins what curl 8.24.0's tool refuses while it sets a transfer up (BL-7529), and what a <c>--retry</c> attempt keeps of the one
/// before (BL-7518), both measured on Windows and Linux.
/// </summary>
[TestClass]
public sealed class SetUpRefusalTests
{
    private const string Url = "http://127.0.0.1:17529/a";

    private const string WriteOut = "[%{exitcode}|%{url_effective}|%{xfer_id}|%{errormsg}]";

    private const string Malformed = "URL using bad/illegal format or missing URL";

    private const string SetoptRefused = "setopt 0x274e got bad argument";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private string Output => Encoding.Latin1.GetString(standardOutput.ToArray());

    private string[] ErrorLines => Encoding.Latin1.GetString(standardError.ToArray()).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [TestMethod]
    [DataRow("http://")]
    [DataRow("ftp://")]
    [DataRow("file://")]
    public async Task RunAsync_UploadToAUrlWithoutAHost_IsRefused(string url)
    {
        await RunAsync(["-sS", "-T", "file", "-w", WriteOut, url, Url]);

        Assert.AreEqual($"[3||-1|{Malformed}]", Output);
    }

    [TestMethod]
    [DataRow("http://a b/x", $"[3||-1|{Malformed}]", "-O")]
    [DataRow("foo://x/y", "[1||-1|Unsupported protocol]", "-O")]
    [DataRow("http://a b/x", $"[43||-1|{SetoptRefused}]", "--interface", "if!")]
    [DataRow("127.0.0.1:1", $"[43||-1|{SetoptRefused}]", "--interface", "if!")]
    [DataRow("foo://x/y", $"[43|foo://x/y|-1|{SetoptRefused}]", "--interface", "if!")]
    [DataRow("http://a b/x", $"[3||-1|{Malformed}]", "--interface", "if!", "-G", "-d", "q")]
    public async Task RunAsync_RefusedAtSetUp_PrintsTheUrlOnlyWhenCurlHadReadIt(string url, string expected, params string[] arguments)
    {
        await RunAsync(["-sS", "-w", WriteOut, .. arguments, url]);
        string serial = Output;
        standardOutput.SetLength(0);
        await RunAsync(["-sS", "-Z", "-w", WriteOut, .. arguments, url]);

        Assert.AreEqual(expected, serial);
        Assert.AreEqual(expected, Output);
    }

    [TestMethod]
    public async Task RunAsync_FirstOfSeveralParallelTransfersRefusedByAnOption_ReportsItAlone()
    {
        await RunAsync(["-sSv", "-Z", "--interface", "if!", "-w", WriteOut, Url, Url, Url]);

        Assert.AreEqual($"[43|{Url}|-1|{SetoptRefused}]", Output);
        CollectionAssert.AreEqual(new[] { $"* {SetoptRefused}", $"curl: (43) {SetoptRefused}" }, ErrorLines);
    }

    [TestMethod]
    [DataRow("43", "A libcurl function was given a bad argument", "--interface", "if!", Url)]
    [DataRow("3", Malformed, "-O", "http://a b/x")]
    [DataRow("1", "Unsupported protocol", "-O", "foo://x/y")]
    public async Task RunAsync_LaterTransferOfTheFirstBatchRefused_StartsNoneAndGivesEachItsCode(string code, string others, params string[] refused)
    {
        await RunAsync(["-sS", "-Z", "-w", WriteOut, Url, "--next", "-sS", "-w", "[%{exitcode}|%{xfer_id}]", .. refused, Url]);

        Assert.AreEqual($"[{code}|{Url}|0|{others}][{code}|-1]", Output);
    }

    [TestMethod]
    [DataRow(2, "--next", "-sS", DisplayName = "The held transfer is of another option group")]
    [DataRow(1, DisplayName = "The held transfer is of the same option group")]
    public async Task RunAsync_QueryOfALaterTransferRefused_GivesOnlyTransfersOfOtherGroupsALine(int lines, params string[] separator)
    {
        await RunAsync(["-sS", "-Z", "-G", "-d", "q", Url, .. separator, "-G", "-d", "q", "http://a b/x"]);

        string[] expected = ["curl: (3) Could not parse the URL, failed to set query", $"curl: (3) {Malformed}"];
        CollectionAssert.AreEqual(expected[..lines], ErrorLines);
    }

    [TestMethod]
    public async Task RunAsync_RetryAfterAnAnsweredChallengeDied_SendsTheAnswerWithItsFirstRequest()
    {
        ScriptedConnector connector = new([
            "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray(),
            [],
            "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray(),
        ]);

        int exitCode = await RunAsync(connector, ["-sS", "--anyauth", "-u", "u:p", "--retry", "1", "--retry-all-errors", "-w", "[%{http_code}|%{num_retries}]", Url]);

        string[] requests = Encoding.ASCII.GetString(connector.Written).Split("\r\n\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("[401|1]", Output);
        CollectionAssert.AreEqual(new[] { false, true, true }, requests.Select(request => request.Contains("Authorization: Basic dTpw", StringComparison.Ordinal)).ToArray());
    }

    private Task<int> RunAsync(string[] arguments) =>
        RunAsync(new ScriptedConnector(["HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray()]), arguments);

    private Task<int> RunAsync(ScriptedConnector connector, string[] arguments)
    {
        InMemoryFileSystem files = new();
        HttpProtocolHandler http = new(connector, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http, new FileProtocolHandler(files)])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                writesProgressMeter: false,
                timeProvider: new ImmediateTimerTimeProvider())
            .RunAsync(arguments);
    }
}

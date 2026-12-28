using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-640 and STD-648 (BL-7502): <c>--retry-all-errors</c> runs a transfer refused before it has a connection
/// again, and neither such a transfer nor a <c>file://</c> source that does not open takes a <c>%{conn_id}</c>.
/// Measured with curl 8.24.0 on Windows and Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd640Tests
{
    private const string Url = "http://127.0.0.1:18640/a";

    private const string WriteOut = "[%{num_retries}|%{exitcode}|%{conn_id}|%{xfer_id}|%{num_connects}]";

    private const string RetryWarning = "Warning: Problem (retrying all errors). Retrying in 1 second. 1 retry left.";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly ImmediateTimerTimeProvider clock = new();

    private string Output => Encoding.Latin1.GetString(standardOutput.ToArray());

    private string[] ErrorLines => Encoding.Latin1.GetString(standardError.ToArray()).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [TestMethod]
    [DataRow("[1|1|-1|1|0]", "foo://x", DisplayName = "an unsupported scheme")]
    [DataRow("[1|3|-1|1|0]", "http://", DisplayName = "a URL without a host")]
    [DataRow("[1|3|-1|1|0]", "http://127.0.0.1:99999/", DisplayName = "a bad port")]
    [DataRow("[1|7|-1|1|0]", "-x", "foo://y", Url, DisplayName = "an unsupported proxy scheme")]
    [DataRow("[1|49|-1|1|0]", "--resolve", "bad", Url, DisplayName = "a malformed --resolve entry")]
    [DataRow("[1|67|-1|1|0]", "--disallow-username-in-url", "http://u@127.0.0.1/", DisplayName = "a refused user name")]
    public async Task RunAsync_RefusedBeforeAConnection_IsRetriedAndTakesNoConnectionId(string expected, params string[] arguments)
    {
        await RunAsync(["-sS", "--retry", "1", "--retry-all-errors", "-w", WriteOut, .. arguments]);

        Assert.AreEqual(expected, Output);
        Assert.HasCount(2, ErrorLines);
        Assert.AreEqual(ErrorLines[0], ErrorLines[1]);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(1) }, clock.Waits.ToArray());
    }

    [TestMethod]
    public async Task RunAsync_HostNameTooLong_IsRetriedAndTakesNoConnectionId()
    {
        await RunAsync(["-sS", "--retry", "1", "--retry-all-errors", "-w", WriteOut, $"http://{new string('a', 65536)}/"]);

        Assert.AreEqual("[1|3|-1|1|0]", Output);
    }

    [TestMethod]
    public async Task RunAsync_RefusedBeforeAConnectionWithoutSilent_WarnsBetweenTheTwoFailures()
    {
        await RunAsync(["--retry", "1", "--retry-all-errors", "foo://x"]);

        CollectionAssert.AreEqual(
            new[] { "curl: (1) Protocol \"foo\" not supported", RetryWarning, "curl: (1) Protocol \"foo\" not supported" },
            ErrorLines);
    }

    [TestMethod]
    public async Task RunAsync_RefusedBeforeAConnectionUnderSilent_WritesNothing()
    {
        await RunAsync(["-s", "--retry", "1", "--retry-all-errors", "foo://x"]);

        Assert.IsEmpty(ErrorLines);
        Assert.HasCount(1, clock.Waits);
    }

    [TestMethod]
    public async Task RunAsync_RefusedBeforeAConnectionWithTraceIds_MarksEachAttemptAndTheNextTransferTakesTheFirstConnection()
    {
        await RunAsync(["-sS", "-v", "--trace-ids", "--retry", "1", "--retry-all-errors", "-w", WriteOut, "foo://x", Url]);

        StringAssert.Contains(Output, "[1|1|-1|1|0]");
        StringAssert.Contains(Output, "|0|0|2|1]");
        Assert.AreEqual("[0-x] * Protocol \"foo\" not supported", ErrorLines[0]);
        Assert.AreEqual("[1-x] * Protocol \"foo\" not supported", ErrorLines[2]);
    }

    [TestMethod]
    public async Task RunAsync_RetriedResponseWithTraceIds_MarksTheSecondAttemptWithItsOwnTransferId()
    {
        await RunAsync(
            ["HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"],
            ["-sS", "-v", "--trace-ids", "--retry", "1", "-w", WriteOut, Url]);

        StringAssert.StartsWith(Output, "[1|0|1|1|");
        Assert.Contains("[0-0] < HTTP/1.1 503 Service Unavailable", ErrorLines);
        Assert.Contains("[1-1] < HTTP/1.1 200 OK", ErrorLines);
    }

    [TestMethod]
    [DataRow("--retry", "1", "foo://x", DisplayName = "--retry alone retries no refusal")]
    [DataRow("--retry-all-errors", "foo://x", DisplayName = "no --retry")]
    [DataRow("--retry", "1", "--retry-all-errors", "-G", "-d", "a", "foo://x", DisplayName = "a -G query on a refused URL")]
    public async Task RunAsync_RefusalCurlDoesNotRetry_IsMadeOnce(params string[] arguments)
    {
        await RunAsync(["-sS", "-w", "[%{num_retries}|%{exitcode}]", .. arguments]);

        Assert.AreEqual("[0|1]", Output);
        Assert.IsEmpty(clock.Waits);
    }

    [TestMethod]
    [DataRow("[0|3|-1|-1|0]", "-G", "-d", "a", "http://a b/", DisplayName = "a -G query on a URL that does not parse")]
    [DataRow("[0|1|-1|-1|0]", "-G", "-d", "a", "foo://x", DisplayName = "a -G query on an unsupported scheme")]
    [DataRow("[0|3|-1|-1|0]", "-T", "file", "http://a b/", DisplayName = "a -T file name for a URL that does not parse")]
    [DataRow("[0|3|-1|-1|0]", "-O", "http://a b/", DisplayName = "-O on a URL that does not parse")]
    [DataRow("[0|43|-1|-1|0]", "--interface", "if!", Url, DisplayName = "an --interface value libcurl refuses")]
    [DataRow("[0|3|-1|-1|0]", "-x", "h:1", "-U", "a%00:b", Url, DisplayName = "a -U user with a NUL byte")]
    public async Task RunAsync_RefusedAtSetUp_TakesNeitherIdAndEndsTheRun(string expected, params string[] arguments)
    {
        await RunAsync(["-sS", "--retry", "1", "--retry-all-errors", "-w", WriteOut, .. arguments, Url]);

        Assert.AreEqual(expected, Output);
        Assert.IsEmpty(clock.Waits);
    }

    [TestMethod]
    [DataRow("-G", "-d", "a", DisplayName = "a -G query on a URL that does not parse")]
    [DataRow("-T", "file", DisplayName = "a -T file name for a URL that does not parse")]
    public async Task RunAsync_UrlRefusedAsAParallelRunSetsUp_TakesNeitherId(params string[] arguments)
    {
        await RunAsync(["-sS", "-Z", "-w", "[%{exitcode}|%{conn_id}|%{xfer_id}]", .. arguments, "http://a b/"]);

        Assert.AreEqual("[3|-1|-1]", Output);
    }

    [TestMethod]
    public async Task RunAsync_QueryRefusedAfterAnotherTransferOfAParallelRunWasSetUp_LeavesThatOneItsTransferId()
    {
        await RunAsync(["-sS", "-Z", "-w", "[%{exitcode}|%{conn_id}|%{xfer_id}]", "-G", "-d", "a", Url, "http://a b/"]);

        Assert.AreEqual("[3|-1|0][3|-1|-1]", Output);
    }

    [TestMethod]
    [DataRow("foo://y", "Unsupported proxy scheme for 'foo://y'")]
    [DataRow("http://h:99999", "Unsupported proxy syntax in 'http://h:99999': Port number was not a decimal number between 0 and 65535")]
    public async Task RunAsync_ProxyCurlCannotUseUnderVerbose_WritesTheRefusalAsAnInfoLineToo(string proxy, string refusal)
    {
        await RunAsync(["-sS", "-v", "-x", proxy, Url]);

        Assert.AreEqual($"* {refusal}", ErrorLines[0]);
        StringAssert.EndsWith(ErrorLines[1], refusal);
    }

    [TestMethod]
    [DataRow("foo://x", "1")]
    [DataRow("http://127.0.0.1:99999/", "3")]
    [DataRow("file:///x", "1")]
    public async Task RunAsync_RedirectToAUrlCurlRefuses_KeepsTheConnectionThatAnsweredIt(string target, string exitCode)
    {
        await RunAsync($"HTTP/1.1 302 Found\r\nLocation: {target}\r\nContent-Length: 0\r\n\r\n", ["-sS", "-L", "-w", "[%{exitcode}|%{conn_id}|%{xfer_id}|%{num_redirects}]", Url]);

        Assert.AreEqual($"[{exitCode}|0|0|1]", Output);
    }

    [TestMethod]
    public async Task RunAsync_FileThatDoesNotOpen_TakesNoConnectionIdSoTheNextTransferTakesTheFirst()
    {
        await RunAsync(["-sS", "-v", "--trace-ids", "-w", WriteOut, "file:///nonexistent-std648", Url]);

        StringAssert.StartsWith(Output, "[0|37|-1|0|0]");
        StringAssert.EndsWith(Output, "[0|0|0|1|1]");
        StringAssert.StartsWith(ErrorLines[0], "[0-x] * Could not open file ");
    }

    private Task<int> RunAsync(string[] arguments) =>
        RunAsync("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello", arguments);

    private Task<int> RunAsync(string response, string[] arguments) => RunAsync([response], arguments);

    private Task<int> RunAsync(string[] responses, string[] arguments)
    {
        HttpProtocolHandler http = new(
            new ScriptedConnector([.. responses.Select(Encoding.Latin1.GetBytes)]),
            new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        InMemoryFileSystem files = new() { UnreadablePaths = { "/nonexistent-std648", @"\nonexistent-std648" } };
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http, new FileProtocolHandler(files)])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                writesProgressMeter: false,
                timeProvider: clock)
            .RunAsync(arguments);
    }
}

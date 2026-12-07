using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-328 on <see cref="HttpProtocolHandler" /> (BL-6481): a 401 or 407
/// that arrives while a body waits for <c>100 Continue</c> and is answered with an authentication
/// retry gives the body up and shuts the connection down, so the retry goes on a new connection
/// and the server never reads the unsent body's bytes as a request. The <c>-v</c> lines are curl
/// 8.23.0's (Schannel), measured with <c>Record-CurlExchange.ps1 -RespondAfterBodyBytes 0</c>
/// (BL-6481 Notes): <c>close instead of sending N more bytes</c> for 2000 unsent bytes or more,
/// <c>unknown amount of</c> for a chunked body, and the two stop lines below 2000; never
/// <c>Need to rewind upload for next request</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd328Tests
{
    private const string Url = "http://127.0.0.1:29081/auth";

    private const string OriginChallenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

    private const string ProxyChallenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 0\r\n\r\n";

    private const string ContinueThenOk = "HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private const string BasicAnswer = "Basic dTpw";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401DuringTheContinueWaitOfA2MBUpload_ClosesAndRetriesOnANewConnection()
    {
        Exchange exchange = await RunAsync(OriginChallenge, OriginOptions(2_000_000));

        AssertRetriedOnANewConnection(exchange, 2_000_000, "Authorization: " + BasicAnswer);
        AssertLinesAfterChallenge(exchange, "< Content-Length: 0", "* close instead of sending 2000000 more bytes", "< ", "* shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyAnyAuth407DuringTheContinueWaitOfA2MBUpload_ClosesAndRetriesOnANewConnection()
    {
        HttpRequestOptions options = OriginOptions(2_000_000) with
        {
            AuthSchemes = HttpAuthSchemes.Basic,
            ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 23128, new NetworkCredential("proxyuser", "proxypass")),
        };

        Exchange exchange = await RunAsync(ProxyChallenge, options);

        AssertRetriedOnANewConnection(exchange, 2_000_000, "Proxy-Authorization: " + BasicAnswer);
        AssertLinesAfterChallenge(exchange, "< Content-Length: 0", "* close instead of sending 2000000 more bytes", "< ", "* shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_401DuringTheContinueWaitWith2000BytesUnsent_WritesTheCloseLine()
    {
        Exchange exchange = await RunAsync(OriginChallenge, OriginOptions(2000, "Expect: 100-continue"));

        AssertRetriedOnANewConnection(exchange, 2000, "Authorization: " + BasicAnswer);
        AssertLinesAfterChallenge(exchange, "< Content-Length: 0", "* close instead of sending 2000 more bytes", "< ", "* shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_401DuringTheContinueWaitWith1999BytesUnsent_WritesTheStopLinesAndStillCloses()
    {
        Exchange exchange = await RunAsync(OriginChallenge, OriginOptions(1999, "Expect: 100-continue"));

        AssertRetriedOnANewConnection(exchange, 1999, "Authorization: " + BasicAnswer);
        AssertLinesAfterChallenge(exchange, "< Content-Length: 0", "* HTTP error before end of send, stop sending", "* abort upload", "< ", "* shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_401DuringTheContinueWaitOfAChunkedUpload_WritesAnUnknownAmount()
    {
        Exchange exchange = await RunAsync(OriginChallenge, OriginOptions(2_000_000, "Transfer-Encoding: chunked"));

        Assert.HasCount(2, exchange.Connector.Targets);
        Assert.IsTrue(exchange.Challenged.IsDisposed);
        AssertLinesAfterChallenge(exchange, "< Content-Length: 0", "* close instead of sending unknown amount of more bytes", "< ", "* shutting down connection #0");
    }

    [TestMethod]
    public async Task ExecuteAsync_Closing401DuringTheContinueWait_RetriesOnANewConnectionWithoutTheCloseLine()
    {
        const string closingChallenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";

        Exchange exchange = await RunAsync(closingChallenge, OriginOptions(2_000_000));

        Assert.HasCount(2, exchange.Connector.Targets);
        Assert.IsTrue(exchange.Challenged.IsDisposed);
        Assert.DoesNotContain(line => line.Contains("close instead of sending", StringComparison.Ordinal), exchange.Events.Events);
    }

    private static HttpRequestOptions OriginOptions(int bodyLength, params string[] headers) =>
        new()
        {
            AuthSchemes = HttpAuthSchemes.Any,
            Body = new BytesBody(new byte[bodyLength], "application/x-www-form-urlencoded"),
            Headers = headers,
        };

    private async Task<Exchange> RunAsync(string challenge, HttpRequestOptions options)
    {
        TurnTakingConnection challenged = new(65536, challenge);
        TurnTakingConnection retried = new(65536, ContinueThenOk);
        QueueConnector connector = QueueConnector.For(challenged, retried);
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Credentials = options.ForwardProxy is null ? new NetworkCredential("u", "p") : null,
            Http = options,
            Events = events,
        };
        Diagnostics.Arrange("challenge, body headers", $"{challenge.Split("\r\n")[0]}, {string.Join(" | ", options.Headers)}");

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, BasicAnswer), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Diagnostics.Act("exit code, response code, connects", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        return new Exchange(connector, challenged, retried, events, result);
    }

    private void AssertRetriedOnANewConnection(Exchange exchange, int bodyLength, string answerHeader)
    {
        string firstRequest = exchange.Challenged.Written;
        int headEnd = firstRequest.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4;
        Diagnostics.Assert("connects, first connection closed, body bytes after the first head", $"2, True, 0", $"{exchange.Connector.Targets.Count}, {exchange.Challenged.IsDisposed}, {firstRequest.Length - headEnd}");
        Assert.HasCount(2, exchange.Connector.Targets);
        Assert.IsTrue(exchange.Challenged.IsDisposed);
        Assert.AreEqual(firstRequest.Length, headEnd, "No body byte may follow the challenged request's head.");
        StringAssert.Contains(exchange.Retried.Written, answerHeader);
        Assert.AreEqual(bodyLength, exchange.Result.Report!.UploadSize);
        Assert.DoesNotContain("* Need to rewind upload for next request", exchange.Events.Events);
    }

    private void AssertLinesAfterChallenge(Exchange exchange, params string[] expected)
    {
        string[] lines = [.. exchange.Events.Events.Select(line => line.TrimEnd('\r', '\n'))];
        int status = Array.FindIndex(lines, line => line.StartsWith("< HTTP/1.1 40", StringComparison.Ordinal));
        string[] actual = [.. lines.Skip(status + 1).Where(line => line.StartsWith("* ", StringComparison.Ordinal) || line.StartsWith("< ", StringComparison.Ordinal)).Skip(1).Take(expected.Length)];
        Diagnostics.Diff("-v lines after the challenge's status line", string.Join('\n', expected), string.Join('\n', actual));
        CollectionAssert.AreEqual(expected, actual);
    }

    private sealed record Exchange(QueueConnector Connector, TurnTakingConnection Challenged, TurnTakingConnection Retried, RecordingTransferEvents Events, TransferResult Result);
}

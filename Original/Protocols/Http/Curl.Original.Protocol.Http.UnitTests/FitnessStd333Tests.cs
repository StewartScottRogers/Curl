using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-333 on <see cref="HttpProtocolHandler" /> (BL-6487): <c>--anyauth -T -</c>,
/// a chunked upload from stdin that cannot be rewound, answered with a 401 while it waits for
/// <c>100 Continue</c>, is retried with credentials, as curl 8.23.0 retries it: none of the body
/// has been read, so there is nothing to rewind. The first connection is shut down with
/// <c>close instead of sending unknown amount of more bytes</c> and the whole body goes out on the
/// second, measured with <c>Record-CurlExchange.ps1 -RespondAfterBodyBytes 0 -Connections 2</c>
/// (BL-6487 Notes): <c>[200 2 2000253 0]</c>. A stdin body that has been read before the 401 is
/// still not resent (ADR-0034).
/// </summary>
[TestClass]
public sealed class FitnessStd333Tests
{
    private const string Url = "http://127.0.0.1:29081/auth";

    private const string Challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private const string BasicAnswer = "Basic dTpw";

    /// <summary>2,000,000 bytes sent in 65524-byte chunks, with their framing and the closing chunk, as curl 8.23.0 counts them.</summary>
    private const long ChunkedUploadSize = 2_000_253;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401DuringTheContinueWaitOfAnUnreadStdinUpload_RetriesWithCredentialsAndSendsTheWholeBody()
    {
        UnrewindableStream stdin = new(new byte[2_000_000]);
        TurnTakingConnection challenged = new(65536, Challenge);
        TurnTakingConnection retried = new(65536, "HTTP/1.1 100 Continue\r\n\r\n" + Ok);
        QueueConnector connector = QueueConnector.For(challenged, retried);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(stdin, connector, events);

        string firstRequest = challenged.Written;
        int headEnd = firstRequest.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4;
        Diagnostics.Assert("exit, code, connects, upload size, body bytes on the first connection", $"Ok, 200, 2, {ChunkedUploadSize}, 0", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}, {result.Report?.UploadSize}, {firstRequest.Length - headEnd}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.HasCount(2, connector.Targets);
        Assert.IsTrue(challenged.IsDisposed);
        Assert.AreEqual(firstRequest.Length, headEnd, "No body byte may follow the challenged request's head.");
        StringAssert.Contains(retried.Written, "Authorization: " + BasicAnswer);
        StringAssert.Contains(retried.Written, "Transfer-Encoding: chunked");
        StringAssert.EndsWith(retried.Written, "\r\n0\r\n\r\n");
        Assert.AreEqual(ChunkedUploadSize, result.Report.UploadSize);
        Assert.Contains("* close instead of sending unknown amount of more bytes", events.Events.Select(line => line.TrimEnd('\r', '\n')));
        Assert.DoesNotContain("* Need to rewind upload for next request", events.Events.Select(line => line.TrimEnd('\r', '\n')));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401AfterAStdinUploadWasRead_IsTheResultWithoutARetry()
    {
        UnrewindableStream stdin = new("hello"u8.ToArray());
        TurnTakingConnection challenged = new(65536, Challenge);
        QueueConnector connector = QueueConnector.For(challenged);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(stdin, connector, events, "Expect:");

        Diagnostics.Assert("exit, code, connects, stdin read", "Ok, 401, 1, True", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}, {stdin.HasBeenRead}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.HasCount(1, connector.Targets);
        Assert.IsTrue(stdin.HasBeenRead);
    }

    private async Task<TransferResult> RunAsync(UnrewindableStream stdin, QueueConnector connector, RecordingTransferEvents events, params string[] headers)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Upload = stdin,
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Any, Headers = headers },
            Events = events,
        };
        Diagnostics.Arrange("upload, headers", $"{stdin.Length}-byte stdin that cannot rewind, {string.Join(" | ", headers)}");

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, BasicAnswer), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Diagnostics.Act("exit code, response code, connects", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}");
        return result;
    }
}

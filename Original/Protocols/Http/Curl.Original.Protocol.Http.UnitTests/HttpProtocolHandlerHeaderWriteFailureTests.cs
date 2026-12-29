using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The <c>-v</c> lines of a head whose header output write fails (BL-7229): curl 8.24.0 reports each header just
/// before it writes it, so the lines end at the one that failed, followed by <c>client returned ERROR on write of N
/// bytes</c>. Measured on Windows with <c>Record-CurlExchange.ps1</c> on 2026-12-23: a <c>-J</c> name from
/// <c>Location</c> or <c>Content-Disposition</c> that cannot be opened, and a <c>-D -</c> pipe closed early.
/// </summary>
[TestClass]
public sealed class HttpProtocolHandlerHeaderWriteFailureTests
{
    private const string Head = "HTTP/1.1 200 OK\r\nA: 1\r\nContent-Disposition: attachment; filename=x.txt\r\nContent-Length: 4\r\n\r\n";

    [TestMethod]
    [DataRow(1, 0, 0, "< HTTP/1.1 200 OK|* client returned ERROR on write of 17 bytes")]
    [DataRow(2, 17, 0, "< HTTP/1.1 200 OK|< A: 1|* client returned ERROR on write of 6 bytes")]
    [DataRow(3, 23, 1, "< HTTP/1.1 200 OK|< A: 1|< Content-Disposition: attachment; filename=x.txt|* client returned ERROR on write of 49 bytes")]
    [DataRow(5, 91, 3, "< HTTP/1.1 200 OK|< A: 1|< Content-Disposition: attachment; filename=x.txt|< Content-Length: 4|< |* client returned ERROR on write of 2 bytes")]
    public async Task ExecuteAsync_HeaderWriteFails_EndsTheHeadAtTheFailedLineAndNamesTheFailure(int failingWrite, int headerSize, int headerCount, string expected)
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(Head + "body", events, new FailingWriteStream(failingWrite, new IOException("Refused.")));

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(expected, HeadEventsOf(events));
        Assert.AreEqual(headerSize, (int)result.Report!.HeaderSize);
        Assert.AreEqual(headerCount, result.Report.HeaderCount);
    }

    /// <summary>
    /// What <c>-w</c> tells of a transfer whose header output fails: the bytes and headers written before the failed
    /// line. Measured with curl 8.24.0 on Windows and Linux (BL-7419): <c>-i -o</c> into a missing folder on a 103 is
    /// <c>103 0 0</c>, and a second head that fails its first line counts the first one's bytes and no header.
    /// </summary>
    [TestMethod]
    [DataRow(1, 103, 0, 0, "< HTTP/1.1 103 Early Hints|* client returned ERROR on write of 26 bytes")]
    [DataRow(2, 103, 26, 0, "< HTTP/1.1 103 Early Hints|< Link: </a>|* client returned ERROR on write of 12 bytes")]
    [DataRow(3, 103, 38, 1, "< HTTP/1.1 103 Early Hints|< Link: </a>|< B: 2|* client returned ERROR on write of 6 bytes")]
    [DataRow(4, 103, 44, 2, "< HTTP/1.1 103 Early Hints|< Link: </a>|< B: 2|< |* client returned ERROR on write of 2 bytes")]
    [DataRow(5, 103, 46, 0, "< HTTP/1.1 103 Early Hints|< Link: </a>|< B: 2|< |< HTTP/1.1 103 Again|* client returned ERROR on write of 20 bytes")]
    [DataRow(7, 200, 68, 0, "< HTTP/1.1 103 Early Hints|< Link: </a>|< B: 2|< |< HTTP/1.1 103 Again|< |< HTTP/1.1 200 OK|* client returned ERROR on write of 17 bytes")]
    [DataRow(8, 200, 85, 0, "< HTTP/1.1 103 Early Hints|< Link: </a>|< B: 2|< |< HTTP/1.1 103 Again|< |< HTTP/1.1 200 OK|< Content-Type: text/y|* client returned ERROR on write of 22 bytes")]
    public async Task ExecuteAsync_WriteFailsAmongInterimHeads_CountsTheLinesBeforeTheFailedOne(int failingWrite, int code, int headerSize, int headerCount, string expected)
    {
        const string Heads = "HTTP/1.1 103 Early Hints\r\nLink: </a>\r\nB: 2\r\n\r\nHTTP/1.1 103 Again\r\n\r\nHTTP/1.1 200 OK\r\nContent-Type: text/y\r\nContent-Length: 0\r\n\r\n";
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(Heads, events, new FailingWriteStream(failingWrite, new IOException("Refused.")));

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(expected, HeadEventsOf(events));
        Assert.AreEqual($"{code} {headerSize} {headerCount}", $"{result.Report!.ResponseCode} {result.Report.HeaderSize} {result.Report.HeaderCount}");
        Assert.AreEqual(failingWrite == 8 ? "text/y" : null, result.Report.ContentType);
    }

    [TestMethod]
    public async Task ExecuteAsync_FoldedHeaderWriteFails_LeavesTheWholeHeaderUncounted()
    {
        TransferResult result = await RunAsync(
            "HTTP/1.1 200 OK\r\nA: 1\r\nB: 2\r\n 3\r\nContent-Length: 0\r\n\r\n",
            new RecordingTransferEvents(),
            new FailingWriteStream(3, new IOException("Refused.")));

        Assert.AreEqual("23 1", $"{result.Report!.HeaderSize} {result.Report.HeaderCount}");
        Assert.AreEqual("A=1,B=2 3", string.Join(",", result.Report.ResponseHeaders.Select(header => $"{header.Key}={header.Value}")));
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectHeaderWriteFails_LeavesTheHeadersAfterItUnreported()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(
            "HTTP/1.1 302 Found\r\nLocation: /d/n.txt\r\nContent-Length: 0\r\n\r\n",
            events,
            new FailingWriteStream(2, new IOException("Refused.")));

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("< HTTP/1.1 302 Found|< Location: /d/n.txt|* client returned ERROR on write of 20 bytes", HeadEventsOf(events));
        Assert.IsNull(result.Report!.RedirectUrl);
        Assert.AreEqual("20 0 Location", $"{result.Report.HeaderSize} {result.Report.HeaderCount} {result.Report.ResponseHeaders.Single().Key}");
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderOutput_ReportsEachHeaderJustBeforeItsWrite()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(Head + "body", events, new LoggingStream(events));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(
            "< HTTP/1.1 200 OK|W HTTP/1.1 200 OK|< A: 1|W A: 1|< Content-Disposition: attachment; filename=x.txt|"
            + "W Content-Disposition: attachment; filename=x.txt|< Content-Length: 4|W Content-Length: 4|W |< ",
            HeadEventsOf(events));
    }

    [TestMethod]
    public async Task ExecuteAsync_PeerClosesAmongTheHeaders_WritesThemAllBeforeTheLastIsReported()
    {
        RecordingTransferEvents events = new();

        await RunAsync("HTTP/1.1 200 OK\r\nA: 1\r\nB: 2\r\n", events, new LoggingStream(events));

        Assert.AreEqual("< HTTP/1.1 200 OK|W HTTP/1.1 200 OK|< A: 1|W A: 1|W B: 2|< B: 2", HeadEventsOf(events));
    }

    /// <summary>The head's <c>&lt;</c> lines, header writes and write-failure line, without line ends, joined by <c>|</c>.</summary>
    private static string HeadEventsOf(RecordingTransferEvents events) =>
        string.Join(
            "|",
            events.Events
                .Where(e => e.StartsWith('<') || e.StartsWith("W ", StringComparison.Ordinal) || e.StartsWith("* client returned", StringComparison.Ordinal))
                .Select(e => e.TrimEnd('\r', '\n')));

    private static async Task<TransferResult> RunAsync(string response, RecordingTransferEvents events, Stream headerOutput)
    {
        ScriptedConnection connection = new(Encoding.Latin1.GetBytes(response), 65536, null);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/s"),
            Output = new MemoryStream(),
            HeaderOutput = headerOutput,
            Events = events,
            Http = new HttpRequestOptions(),
        };

        return await new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context);
    }

    /// <summary>A header output that adds each line written to the events, marked <c>W </c>.</summary>
    private sealed class LoggingStream(RecordingTransferEvents events) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            events.Events.Add("W " + Encoding.Latin1.GetString(buffer.Span));
            return base.WriteAsync(buffer, cancellationToken);
        }
    }
}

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
    [DataRow(1, "< HTTP/1.1 200 OK|* client returned ERROR on write of 17 bytes")]
    [DataRow(2, "< HTTP/1.1 200 OK|< A: 1|* client returned ERROR on write of 6 bytes")]
    [DataRow(3, "< HTTP/1.1 200 OK|< A: 1|< Content-Disposition: attachment; filename=x.txt|* client returned ERROR on write of 49 bytes")]
    [DataRow(5, "< HTTP/1.1 200 OK|< A: 1|< Content-Disposition: attachment; filename=x.txt|< Content-Length: 4|< |* client returned ERROR on write of 2 bytes")]
    public async Task ExecuteAsync_HeaderWriteFails_EndsTheHeadAtTheFailedLineAndNamesTheFailure(int failingWrite, string expected)
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(Head + "body", events, new FailingWriteStream(failingWrite, new IOException("Refused.")));

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(expected, HeadEventsOf(events));
        Assert.AreEqual(Head.Length, (int)result.Report!.HeaderSize);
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

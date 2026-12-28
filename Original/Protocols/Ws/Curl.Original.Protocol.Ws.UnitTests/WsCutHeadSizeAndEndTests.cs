using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins the size reported for a reply head <c>-m</c> cut, which the engine words as "out of N bytes", and the
/// <c>-v</c> line a refused reply only the close can end gets, as curl 8.24.0 does (measured, BL-7456).
/// </summary>
[TestClass]
public sealed class WsCutHeadSizeAndEndTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\n";

    private const string Five = "Content-Length: 5\r\n";

    [TestMethod]
    [DataRow(Ok + Five + "A: 1\r\n", false, "down 0/5")]
    [DataRow(Ok + Five, false, "")]
    [DataRow(Ok + Five + "B", false, "down 0/5")]
    [DataRow(Ok + Five + "A: 1\r\n", true, "")]
    [DataRow("HTTP/1.1 204 No\r\n", false, "down 0/0")]
    [DataRow("HTTP/1.1 304 No\r\n" + Five, false, "down 0/0")]
    [DataRow("HTTP/1.1 101 S\r\n" + Five + "A: 1\r\n", false, "")]
    [DataRow("HTTP/1.1 103 E\r\n" + Five + "\r\n" + Ok + "A: 1\r\n", false, "")]
    public async Task ExecuteAsync_CancelledInAHead_ReportsTheSizeItsActedHeadersGave(string reply, bool ignoresContentLength, string reported)
    {
        using var cancellation = new CancellationTokenSource();
        var progress = new RecordingProgress();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation), null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ws://h/"),
            Output = new MemoryStream(),
            Progress = progress,
            CancellationToken = cancellation.Token,
            Http = new HttpRequestOptions { IgnoreContentLength = ignoresContentLength },
        };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30)));

        Assert.AreEqual(reported, string.Join('|', progress.Reports.Where(report => report.StartsWith("down ", StringComparison.Ordinal))));
    }

    [TestMethod]
    [DataRow(Ok + "\r\n", false, true)]
    [DataRow("HTTP/1.1 103 E\r\nA: 1\r\n\r\n" + Ok + "\r\n", false, true)]
    [DataRow("HTTP/1.1 404 N\r\nA: 1\r\n\r\n", false, true)]
    [DataRow(Ok + Five + "\r\n", false, false)]
    [DataRow(Ok + "Content-Length: 99999999999999999999\r\n\r\n", false, false)]
    [DataRow(Ok + "Transfer-Encoding: chunked\r\n\r\n", false, false)]
    [DataRow(Ok + "Connection: close\r\n\r\n", false, false)]
    [DataRow("HTTP/1.0 200 OK\r\n\r\n", false, false)]
    [DataRow("HTTP/1.1 204 N\r\n\r\n", false, false)]
    [DataRow("HTTP/1.1 304 N\r\n\r\n", false, false)]
    [DataRow(Ok + "\r\n", true, false)]
    public async Task ExecuteAsync_RefusedReplyOnlyTheCloseCanEnd_SaysSoBeforeTheRefusal(string reply, bool noBody, bool said)
    {
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), Events = events, NoBody = noBody })
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        int line = events.Transcript.ToList().IndexOf("* no chunk, no close, no size. Assume close to signal end");
        Assert.AreEqual(said, line >= 0);
        if (said)
        {
            StringAssert.StartsWith(events.Transcript.ElementAt(line + 1), "* Refused WebSocket upgrade: ");
        }
    }

    [TestMethod]
    [DataRow(Ok + "Content-Length: 99999999999999999999\r\nA: 1\r\n", 1)]
    [DataRow("HTTP/1.1 103 E\r\n\r\n" + Ok + "Content-Length: 99999999999999999999\r\nA: 1\r\n", 1)]
    [DataRow("HTTP/1.1 204 N\r\nContent-Length: 99999999999999999999\r\nA: 1\r\n", 0)]
    public async Task ExecuteAsync_CancelledAfterAnOverflowingLength_SaysSoBeforeItsHeader(string reply, int lines)
    {
        using var cancellation = new CancellationTokenSource();
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation), null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), Events = events, CancellationToken = cancellation.Token };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30)));

        List<string> shown = [.. events.Transcript];
        Assert.AreEqual(lines, shown.Count(line => line == "* Overflow Content-Length: value"));
        if (lines > 0)
        {
            StringAssert.StartsWith(shown[shown.IndexOf("* Overflow Content-Length: value") + 1], "< Content-Length: ");
        }
    }
}

using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins what is made of <c>ws</c> reply heads cut by the close or by <c>-m</c>, as curl 8.24.0 does (measured on
/// Windows and Linux, BL-7443, BL-7444, BL-7447). <c>-v</c> lines are those after the first status line, without the
/// connection's closing line, joined with <c>|</c>.
/// </summary>
[TestClass]
public sealed class WsCutHeadMeasuredCasesTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    private const string Five = "Content-Length: 5\r\n";

    private const string OneThenTwo = "Content-Length: 1\r\nContent-Length: 2\r\n";

    private const string Overflow = "Content-Length: 99999999999999999999\r\n";

    private const string Missing5 = "* transfer closed with 5 bytes remaining to read";

    private const string Missing1 = "* transfer closed with 1 bytes remaining to read";

    private const string BadLength = "* Invalid Content-Length: value";

    private const string Invalid = "* Invalid response header";

    [TestMethod]
    [DataRow(Ok + Five + "A: 1\r\n", CurlExitCode.PartialFile, Ok + Five + "A: 1\r\n", 2, "< " + Five + "|" + Missing5 + "|< A: 1\r\n")]
    [DataRow(Ok + Five, CurlExitCode.Ok, Ok + Five, 1, "< " + Five)]
    [DataRow(Ok + Five + "X", CurlExitCode.PartialFile, Ok + Five, 1, "< " + Five + "|" + Missing5 + "|< X")]
    [DataRow(Ok + OneThenTwo, CurlExitCode.PartialFile, Ok + OneThenTwo, 2, "< Content-Length: 1\r\n|" + Missing1 + "|< Content-Length: 2\r\n")]
    [DataRow(Ok + OneThenTwo + "A: 1\r\n", CurlExitCode.WeirdServerReply, Ok + "Content-Length: 1\r\n", 1, "< Content-Length: 1\r\n|" + BadLength)]
    [DataRow(Ok + "Content-Length: x\r\nA: 1\r\n", CurlExitCode.WeirdServerReply, Ok, 0, BadLength)]
    [DataRow(Ok + Overflow + "A: 1\r\n", CurlExitCode.Ok, Ok + Overflow + "A: 1\r\n", 2, "* Overflow Content-Length: value|< " + Overflow + "|< A: 1\r\n")]
    [DataRow(Ok + Overflow, CurlExitCode.Ok, Ok + Overflow, 1, "< " + Overflow)]
    [DataRow(Ok + "A: 1\r\r", CurlExitCode.Ok, Ok + "A: 1\r\r", 1, "< A: 1\r\r")]
    [DataRow(Ok + "Location: /a\r\nLocation: /b\r", CurlExitCode.Ok, Ok + "Location: /a\r\nLocation: /b\r", 2, "< Location: /a\r\n|< Location: /b\r")]
    [DataRow(Ok + "A: 1\r\n x\r", CurlExitCode.Ok, Ok + "A: 1 x\r", 1, "< A: 1 x\r")]
    [DataRow(Ok + " \r", CurlExitCode.Ok, Ok, 0, "<  \r")]
    [DataRow(Ok + "bad\r", CurlExitCode.Ok, Ok, 0, "< bad\r|" + Invalid)]
    [DataRow(Ok + "A: 1\r\nbad\r", CurlExitCode.Ok, Ok + "A: 1\r\n", 1, "< A: 1\r\n|< bad\r|" + Invalid)]
    [DataRow(Interim + "A: 1\r", CurlExitCode.GotNothing, Interim + "A: 1\r", 1, "< A: 1\r|* Empty reply from server")]
    [DataRow(Interim + "A: 1\r\n\r\n\r", CurlExitCode.WeirdServerReply, Interim + "A: 1\r\n\r\n\r", 0, "< A: 1\r\n|< \r\n|* Invalid status line|< \r")]
    public async Task ExecuteAsync_HeadCutByTheClose_EndsAsCurlEndsIt(string reply, CurlExitCode exitCode, string written, int headers, string shown)
    {
        MemoryStream headerOutput = new();
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), headerOutput, events, new HttpRequestOptions());

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(written.Length, result.Report!.HeaderSize);
        Assert.AreEqual(headers, result.Report.PseudoHeaders.Count);
        Assert.AreEqual(shown, Shown(events));
    }

    [TestMethod]
    [DataRow(true, null, Ok + Five + "A: 1\r\n", CurlExitCode.Ok)]
    [DataRow(false, 3L, Ok + Overflow + "A: 1\r\n", CurlExitCode.FilesizeExceeded)]
    public async Task ExecuteAsync_HeadCutByTheClose_HonoursNoBodyAndTheFileSizeLimit(bool noBody, long? maxFileSize, string reply, CurlExitCode exitCode)
    {
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), NoBody = noBody, MaxFileSize = maxFileSize })
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(exitCode, result.ExitCode);
    }

    [TestMethod]
    [DataRow(Ok + "Location: /a\r\nLocation: /b\r\nA", "Multiple Location headers", Ok + "Location: /a\r\n")]
    [DataRow(Ok + "Content-Length: x\r\nA", "Invalid Content-Length: value", Ok)]
    [DataRow(Ok + OneThenTwo + "A", "Invalid Content-Length: value", Ok + "Content-Length: 1\r\n")]
    [DataRow(Interim + "A: \0\r\nZ", "NUL byte in header", Interim)]
    public async Task ExecuteAsync_RefusedLineFollowedByAByteAndHeldOpen_IsRefusedAtOnce(string reply, string message, string written)
    {
        using var cancellation = new CancellationTokenSource();
        var headerOutput = new MemoryStream();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation), null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headerOutput, CancellationToken = cancellation.Token })
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
    }

    [TestMethod]
    [DataRow(Ok + "Location: /a\r\nLocation: /b\r\n", Ok + "Location: /a\r\nLocation: /b\r\n", "< Location: /a\r\n", "Location: /b\r\n", null)]
    [DataRow(Ok + "A: 1\r\n", Ok + "A: 1\r\n", "", "A: 1\r\n", null)]
    [DataRow(Interim + "A: 1\r\n", Interim + "A: 1\r\n", "", "A: 1\r\n", null)]
    [DataRow(Interim + "A: 1\r\n\r\n", Interim + "A: 1\r\n\r\n", "< A: 1\r\n|< \r\n", null, null)]
    [DataRow(Ok, Ok, "", null, null)]
    [DataRow(Ok + "A: 1\r\nB: 2\r", Ok + "A: 1\r\nB: 2\r", "< A: 1\r\n", "B: 2\r", null)]
    [DataRow(Ok + "A: 1\r", Ok + "A: 1\r", "", "A: 1\r", null)]
    [DataRow(Ok + "A: 1\r\n \r", Ok + "A: 1 \r", "", "A: 1 \r", null)]
    [DataRow(Ok + "A: 1\r\n ", Ok, "", "A: 1", null)]
    [DataRow(Ok + " ", Ok, "", null, null)]
    [DataRow(Ok + "bad\r", Ok, "", "bad\r", "Invalid response header")]
    [DataRow(Ok + "\r", Ok, "", "\r", null)]
    public async Task ExecuteAsync_CancelledInAHead_HandsTheEngineWhatNoByteShowedWhole(string reply, string written, string shownBefore, string? held, string? info)
    {
        using var cancellation = new CancellationTokenSource();
        var headerOutput = new MemoryStream();
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation), null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headerOutput, Events = events, CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30)));

        byte[]? heldBytes = (byte[]?)cancelled.Data["Curl.Engine.HeadBytesHeldAtTimeout"];
        Assert.AreEqual(held, heldBytes is null ? null : Encoding.Latin1.GetString(heldBytes));
        Assert.AreEqual(info, (string?)cancelled.Data["Curl.Engine.HeadInfoLineAtTimeout"]);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(shownBefore, Shown(events));
    }

    private static string Shown(RecordingTransferEvents events) =>
        string.Join('|', events.Transcript.SkipWhile(line => !line.StartsWith("< HTTP/", StringComparison.Ordinal))
            .Skip(1)
            .Where(line => !line.Contains("onnection #", StringComparison.Ordinal)));

    private static ValueTask<TransferResult> RunAsync(IConnection connection, Stream headerOutput, RecordingTransferEvents events, HttpRequestOptions options) =>
        new(new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headerOutput, Events = events, Http = options })
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30)));
}

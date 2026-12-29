using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins how a <c>ws</c> reply's status line the peer's close cuts ends (BL-7402), as curl 8.24.0 ends it (measured with
/// its official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class WsCutStatusLineTests
{
    private const string Interim = "HTTP/1.1 103 E\r\n\r\n";

    private const string Invalid = "Invalid response header";

    private const string Empty = "Empty reply from server";

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r", "HTTP/1.1 200 OK\r", Invalid)]
    [DataRow("HTTP/1.1 101 X\r", "HTTP/1.1 101 X\r", Invalid)]
    [DataRow(Interim + "HTTP/1.1 200 OK\r", "HTTP/1.1 200 OK\r", Invalid)]
    [DataRow("HTTP/1.1 200 OK", "HTTP/1.1 200 OK", Empty)]
    public async Task ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes(string reply, string cutLine, string message)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());
        var events = new RecordingTransferEvents();
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), Events = events };

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.Contains(events.Transcript, "< " + cutLine, string.Join(" | ", events.Transcript));
        string[] expected = message == Invalid ? [Invalid, Empty, "shutting down connection #0"] : [Empty, "shutting down connection #0"];
        CollectionAssert.AreEqual(expected, events.Info.TakeLast(expected.Length).ToArray());
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r", "Invalid response header")]
    [DataRow("HTTP/1.1 200 OK", null)]
    public async Task ExecuteAsync_CancelledInTheStatusLine_HandsWhatCameToTheEngine(string reply, string? info)
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation);
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        Assert.AreEqual(reply, Encoding.Latin1.GetString((byte[])cancelled.Data["Curl.Engine.HeadBytesHeldAtTimeout"]!));
        Assert.AreEqual(info, (string?)cancelled.Data["Curl.Engine.HeadInfoLineAtTimeout"]);
    }
}

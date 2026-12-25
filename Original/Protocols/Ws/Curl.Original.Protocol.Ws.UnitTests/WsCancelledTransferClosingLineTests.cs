using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins the closing line a <c>ws</c> transfer that <c>-m</c> or <c>-Y</c> ends hands the engine to write under
/// <c>-v</c>, as curl 8.24.0 (Windows) writes it before and after the <c>101</c> (BL-7117).
/// </summary>
[TestClass]
public sealed class WsCancelledTransferClosingLineTests
{
    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    [TestMethod]
    [DataRow("", DisplayName = "before the 101")]
    [DataRow(Head101, DisplayName = "after the 101")]
    public async Task ExecuteAsync_Cancelled_CarriesTheClosingLineOnTheCancellation(string reply)
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new CancelledAfterReplyConnection(System.Text.Encoding.Latin1.GetBytes(reply), cancellation);
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        Assert.AreEqual("closing connection #0", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
    }
}

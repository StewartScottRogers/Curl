using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins what is kept of bytes refused as a status line after a <c>103</c> head (BL-7403), as curl 8.24.0 keeps them
/// (measured with its official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class WsRefusedLineAfterInterimHeadTests
{
    private const string Interim = "HTTP/1.1 103 E\r\n\r\n";

    [TestMethod]
    [DataRow("\r", "\r", false)]
    [DataRow("\r\n", "\r\n", false)]
    [DataRow("\n", "\n", false)]
    [DataRow("\r\r", "\r\r", false)]
    [DataRow("bad\r\n", "", true)]
    public async Task ExecuteAsync_RefusedStatusLineAfterAnInterimHead_KeepsOnlyALineEnding(string refused, string kept, bool drawsInvalid)
    {
        var events = new RecordingTransferEvents();
        var headers = new MemoryStream();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Interim + refused));
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headers, Events = events });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Interim + kept, Encoding.Latin1.GetString(headers.ToArray()));
        Assert.AreEqual((Interim + kept).Length, result.Report!.HeaderSize);
        CollectionAssert.Contains(events.Transcript, "< " + refused);
        Assert.AreEqual(drawsInvalid, events.Info.Contains("Invalid response header"));
    }
}

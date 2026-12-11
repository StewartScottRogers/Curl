using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-463: a reply refused for its Content-Length still reports the head bytes received before the refused
/// line as <c>%{size_header}</c>, as curl 8.23.0 does ([8 200 26], [8 404 28], [8 200 45]).
/// </summary>
[TestClass]
public sealed class FitnessStd463Tests
{
    [TestMethod]
    [DataRow("RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: -1\r\n\r\n", 200, 26)]
    [DataRow("RTSP/1.0 404 Nope\r\nCSeq: 1\r\nContent-Length: abc\r\n\r\n", 404, 28)]
    [DataRow("RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 5\r\nContent-Length: 3\r\n\r\nhello", 200, 45)]
    public async Task ExecuteAsync_ContentLengthRefused_ReportsTheHeadBytesBeforeTheRefusedLine(string reply, int status, int headerSize)
    {
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)))), new RecordingAuthenticator(), null, null, new RtspSessionState());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("rtsp://127.0.0.1:47951/x"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(status, result.Report?.ResponseCode);
        Assert.AreEqual(headerSize, result.Report?.HeaderSize);
    }
}

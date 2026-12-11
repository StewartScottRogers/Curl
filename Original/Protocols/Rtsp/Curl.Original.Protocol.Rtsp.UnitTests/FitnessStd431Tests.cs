using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-431: a reply head refused for its Content-Length still reports the status line it parsed as the response
/// code, as curl 8.23.0 does (exit 8, <c>%{response_code}</c> 200).
/// </summary>
[TestClass]
public sealed class FitnessStd431Tests
{
    private static RtspProtocolHandler Handler(ScriptedConnection server) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, null, new RtspSessionState());

    [TestMethod]
    public async Task ExecuteAsync_InvalidContentLength_FailsWith8AndKeepsTheParsedStatusAsTheResponseCode()
    {
        byte[] reply = Encoding.Latin1.GetBytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: -1\r\n\r\n");

        TransferResult result = await Handler(new ScriptedConnection(reply)).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("rtsp://127.0.0.1:47951/x"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedStatusLine_KeepsNoResponseCode()
    {
        byte[] reply = Encoding.Latin1.GetBytes("RTSP/1.0 abc\r\nCSeq: 1\r\n\r\n");

        TransferResult result = await Handler(new ScriptedConnection(reply)).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("rtsp://127.0.0.1:47951/x"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0, result.Report?.ResponseCode ?? 0);
    }
}

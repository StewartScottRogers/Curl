using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-355: the curl tool's RTSP transfer does not follow a <c>Location</c> under <c>-L</c>, so it reports no
/// redirect target and exits 0 with the 3xx reply written (measured on curl 8.22.0), while a libcurl RTSP request
/// still reports one (upstream test3233).
/// </summary>
[TestClass]
public sealed class FitnessStd355Tests
{
    private const string Url = "rtsp://127.0.0.1:47950/x";

    private const string MovedReply = "RTSP/1.0 301 Moved\r\nCSeq: 1\r\nLocation: rtsp://127.0.0.1:1/z\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_ToolTransferReplyWithALocation_ReportsNoRedirectUrlAndExitsOk()
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes(MovedReply));
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, null, new RtspSessionState());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(301, result.Report?.ResponseCode);
        Assert.IsNull(result.Report?.RedirectUrl);
    }

    [TestMethod]
    public async Task ExecuteAsync_LibcurlRequestReplyWithALocation_StillReportsTheRedirectUrl()
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes(MovedReply));
        var settings = new RtspRequestSettings { Kind = RtspRequestKind.Options, StreamUri = Url };
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, settings, new RtspSessionState());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual("rtsp://127.0.0.1:1/z", result.Report?.RedirectUrl);
    }
}

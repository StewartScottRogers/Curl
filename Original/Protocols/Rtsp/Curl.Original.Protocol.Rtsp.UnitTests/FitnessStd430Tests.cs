using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-430: a 1xx interim reply is not the final reply. Its head is shown and the next head is read, so the final
/// status, headers and body are kept, as curl 8.23.0 does.
/// </summary>
[TestClass]
public sealed class FitnessStd430Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";
    private const string Interim = "RTSP/1.0 100 Continue\r\nCSeq: 1\r\n\r\n";
    private const string Final = "RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 5\r\n\r\nhello";

    private static RtspProtocolHandler Handler(ScriptedConnection server) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, null, new RtspSessionState());

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyBeforeFinalInOneRead_ReportsTheFinalStatusAndBody()
    {
        var output = new MemoryStream();
        var headers = new MemoryStream();

        TransferResult result = await Handler(new ScriptedConnection(Bytes(Interim + Final))).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = output, HeaderOutput = headers });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(5, result.Report?.DownloadSize);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(
            "RTSP/1.0 100 Continue\r\nCSeq: 1\r\n\r\nRTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 5\r\n\r\n",
            Encoding.Latin1.GetString(headers.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyAndFinalInSeparateReads_ReportsTheFinalStatusAndBody()
    {
        var output = new MemoryStream();

        TransferResult result = await Handler(new ScriptedConnection(Bytes(Interim), Bytes(Final))).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = output });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyThenClose_FailsWith52AndKeepsTheInterimStatus()
    {
        TransferResult result = await Handler(new ScriptedConnection(Bytes(Interim))).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(100, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_StatusBelow100_IsTheFinalReply()
    {
        TransferResult result = await Handler(new ScriptedConnection(Bytes("RTSP/1.0 099 Odd\r\nCSeq: 1\r\n\r\n"))).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(99, result.Report?.ResponseCode);
    }
}

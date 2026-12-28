using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-650 and STD-651 as curl 8.24.0 does them: a chunked reply has no body whatever <c>Content-Length</c> says, and
/// a refused reply head keeps its status, size and the header lines read before the refusal for <c>--write-out</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd650651Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";
    private const string Start = "RTSP/1.0 200 OK\r\nCSeq: 1\r\n";

    private static async Task<(TransferResult Result, byte[] Body)> RunAsync(string reply)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), null, null, new RtspSessionState());
        var output = new MemoryStream();
        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = output });
        return (result, output.ToArray());
    }

    [TestMethod]
    [DataRow("Content-Length: 2\r\nTransfer-Encoding: chunked\r\n\r\nhi")]
    [DataRow("Transfer-Encoding: chunked\r\nContent-Length: 2\r\n\r\nhi")]
    [DataRow("Content-Length: 12\r\nTransfer-Encoding: Chunked\r\n\r\n2\r\nhi\r\n0\r\n\r\n")]
    [DataRow("Transfer-Encoding: chunked\r\n\r\n2\r\nhi\r\n0\r\n\r\n")]
    public async Task ExecuteAsync_ChunkedReply_WritesNoBody(string rest)
    {
        (TransferResult result, byte[] body) = await RunAsync(Start + rest);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsEmpty(body);
    }

    [TestMethod]
    [DataRow("Content-Length: abc\r\n\r\n", CurlExitCode.WeirdServerReply, 26, 1)]
    [DataRow("Content-Length: 2\r\nContent-Length: 3\r\n\r\n", CurlExitCode.WeirdServerReply, 45, 2)]
    [DataRow("A: b\r\nContent-Length: abc\r\nC: d\r\n\r\n", CurlExitCode.WeirdServerReply, 32, 2)]
    public async Task ExecuteAsync_RefusedContentLength_KeepsTheStatusSizeAndHeaderCountBeforeIt(string rest, CurlExitCode exitCode, int headerSize, int headerCount)
    {
        (TransferResult result, _) = await RunAsync(Start + rest);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(headerSize, result.Report?.HeaderSize);
        Assert.HasCount(headerCount, result.Report!.PseudoHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadOverTheLimit_KeepsTheStatusSizeAndHeaderCountBeforeTheLongLine()
    {
        (TransferResult result, _) = await RunAsync(Start + "X: " + new string('a', 120000) + "\r\n\r\n");

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(26, result.Report?.HeaderSize);
        Assert.HasCount(1, result.Report!.PseudoHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_FirstLineOverTheLimit_ReportsNoStatus()
    {
        (TransferResult result, _) = await RunAsync("RTSP/" + new string('a', 120000));

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode);
        Assert.AreEqual(0, result.Report?.ResponseCode);
        Assert.AreEqual(0, result.Report?.HeaderSize);
    }
}

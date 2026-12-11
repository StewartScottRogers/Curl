using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins a <c>-T</c> upload the server cuts off partway (BL-6680, the STD-422 follow-up). System32 curl.exe 8.23.0 against
/// a loopback server that read part of a 5 MB upload and closed ended <c>[101 0 N 56]</c> with
/// <c>curl: (56) Recv failure: Connection was reset</c>: the server's reset fails curl's read before its send, and
/// <c>%{size_upload}</c> N counts the whole 65 550-byte frames handed to the socket, which varies run to run with the
/// socket buffers (196 650, 393 300, 458 850, 3 146 400 over eight runs) but is never zero.
/// </summary>
[TestClass]
public sealed class WsProtocolHandlerCutOffUploadTests
{
    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    private const int FrameBytes = 65_536 + 14;

    [TestMethod]
    public async Task ExecuteAsync_ServerResetsMidUpload_ReportsTheReceiveFailureAndTheFramesSent()
    {
        TransferResult result = await UploadAsync(new ResettingUploadConnection(Encoding.Latin1.GetBytes(Head101), framesBeforeFailing: 2, resets: true));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(101, result.Report!.ResponseCode);
        Assert.AreEqual(2L * FrameBytes, result.Report.UploadSize);
        Assert.AreEqual(0L, result.Report.DownloadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesMidUpload_ReportsTheSendFailureAndTheFramesSent()
    {
        TransferResult result = await UploadAsync(new ResettingUploadConnection(Encoding.Latin1.GetBytes(Head101), framesBeforeFailing: 3, resets: false));

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(3L * FrameBytes, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerResetsMidUploadAfterEchoingAFrame_WritesTheEchoedFrameThenReportsTheReceiveFailure()
    {
        MemoryStream output = new();
        byte[] echo = [0x82, 5, .. "hello"u8.ToArray()];
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47903/up"),
            Output = output,
            Upload = new MemoryStream(new byte[8 * 65_536]),
        };
        var connection = new EchoThenResetUploadConnection(Encoding.Latin1.GetBytes(Head101), echo, framesBeforeFailing: 2);

        TransferResult result = await new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), new FixedRandomSource())
            .ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual(7L, result.Report!.DownloadSize);
    }

    private static async Task<TransferResult> UploadAsync(ResettingUploadConnection connection)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47902/up"),
            Output = new MemoryStream(),
            Upload = new MemoryStream(new byte[8 * 65_536]),
        };

        return await new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), new FixedRandomSource())
            .ExecuteAsync(context);
    }
}

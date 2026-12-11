using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins a <c>-T</c> upload to a server that echoes it with back-pressure (BL-6621, fitness finding STD-422): curl
/// 8.23.0 reads while it sends, so against a raw-socket echo mock a 1 MB upload ends <c>[101 1048736 1048800 0]</c>;
/// a handler that sent the whole upload before reading left the server blocked in its send, and the upload ended
/// with <c>curl: (55) Send failure: Connection was reset</c>.
/// </summary>
[TestClass]
public sealed class WsProtocolHandlerBackPressureUploadTests
{
    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_EchoServerWithBackPressure_ReadsWhileUploadingAndGetsTheWholeEcho()
    {
        // Four 65 536-byte frames: 14-byte masked heads up (262 200 bytes), 10-byte heads back (262 184 bytes); the
        // server holds no more than two echoed frames unread before a further frame resets the connection.
        byte[] file = new byte[4 * 65_536];
        for (int index = 0; index < file.Length; index++)
        {
            file[index] = (byte)(index * 7);
        }

        var connection = new BackPressureEchoConnection(Encoding.Latin1.GetBytes(Head101), window: 2 * 65_546, closesAfterUploading: 262_200);
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47901/echo"),
            Output = output,
            Upload = new MemoryStream(file),
        };

        TransferResult result = await new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), new FixedRandomSource())
            .ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(101, result.Report!.ResponseCode);
        Assert.AreEqual(262_184L, result.Report.DownloadSize);
        Assert.AreEqual(262_200L, result.Report.UploadSize);
        CollectionAssert.AreEqual(file, output.ToArray());
    }
}

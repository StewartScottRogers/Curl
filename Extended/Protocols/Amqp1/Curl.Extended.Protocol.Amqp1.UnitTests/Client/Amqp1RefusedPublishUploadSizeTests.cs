using Curl.Extended.Protocol.Amqp1.Frames;
using Curl.Protocol.Abstractions;
using static Curl.Extended.Protocol.Amqp1.Client.Amqp1ServerBytes;

namespace Curl.Extended.Protocol.Amqp1.Client;

/// <summary>EXT-198 (BL-6669): a refused amqp1:// publish reports the body bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>.</summary>
[TestClass]
public sealed class Amqp1RefusedPublishUploadSizeTests
{
    [TestMethod]
    public async Task ExecuteAsync_RejectedPostData_ReportsTheBodyBytesSent()
    {
        TransferResult result = await RunRejectedAsync(new TransferContext { Url = CurlUrl.Parse("amqp1://broker/q"), Output = new MemoryStream(), PostData = "hello"u8.ToArray() });

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(5L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_RejectedUpload_ReportsTheSameBodyBytesSent()
    {
        TransferResult result = await RunRejectedAsync(new TransferContext { Url = CurlUrl.Parse("amqp1://broker/q"), Output = new MemoryStream(), Upload = new MemoryStream("hello"u8.ToArray()) });

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(5L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    private static ValueTask<TransferResult> RunRejectedAsync(TransferContext context)
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Flow(1), .. Disposition(State(Amqp1CompositeType.Rejected))]);
        return new Amqp1ProtocolHandler(new ScriptedAmqp1Connector(ConnectResult.Connected(connection))).ExecuteAsync(context);
    }
}

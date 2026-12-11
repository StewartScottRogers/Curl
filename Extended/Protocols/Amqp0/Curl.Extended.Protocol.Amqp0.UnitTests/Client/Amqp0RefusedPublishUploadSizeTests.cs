using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>EXT-198 (BL-6669): a basic.nack'd amqp:// publish reports the body bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>.</summary>
[TestClass]
public sealed class Amqp0RefusedPublishUploadSizeTests
{
    [TestMethod]
    public async Task ExecuteAsync_NackedPostData_ReportsTheBodyBytesSent()
    {
        TransferResult result = await RunNackedAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), PostData = "hello"u8.ToArray() });

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(5L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_NackedUpload_ReportsTheSameBodyBytesSent()
    {
        TransferResult result = await RunNackedAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), Upload = new MemoryStream("hello"u8.ToArray()) });

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(5L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailureBeforeThePublish_ReportsNoBytesSent()
    {
        ScriptedAmqp0Connection connection = new([.. Frame(new Amqp0ConnectionClose(403, "ACCESS_REFUSED", 0, 0))]);

        TransferResult result = await Handler(connection).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), PostData = "hello"u8.ToArray() });

        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    private static ValueTask<TransferResult> RunNackedAsync(TransferContext context) =>
        Handler(new ScriptedAmqp0Connection([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicNack(1, false, false), 1), .. Frame(new Amqp0ChannelCloseOk(), 1), .. Frame(new Amqp0ConnectionCloseOk())])).ExecuteAsync(context);

    private static Amqp0ProtocolHandler Handler(ScriptedAmqp0Connection connection) => new(new ScriptedAmqp0Connector(ConnectResult.Connected(connection)));

    private static byte[] Opened() =>
    [
        .. Frame(new Amqp0ConnectionStart(0, 9, Amqp0FieldTable.Empty, "PLAIN AMQPLAIN", "en_US")),
        .. Frame(new Amqp0ConnectionTune(0, 0, 60)),
        .. Frame(new Amqp0ConnectionOpenOk()),
        .. Frame(new Amqp0ChannelOpenOk(), 1),
        .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1),
    ];

    private static byte[] Frame(Amqp0Method method, ushort channel = 0) => method.ToFrame(channel).ToBytes();
}

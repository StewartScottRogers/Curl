using Curl.Extended.Protocol.Kafka.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>EXT-198 (BL-6715, ADR-1610): a refused Kafka produce reports the record value bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>.</summary>
[TestClass]
public sealed class KafkaRefusedPublishUploadSizeTests
{
    private const short MessageTooLarge = 10;

    [TestMethod]
    public async Task ExecuteAsync_PostDataRefusedByTheBroker_ReportsTheValueBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("kafka://broker/orders/2"), Output = new MemoryStream(), PostData = "hello1"u8.ToArray() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadRefusedByTheBroker_ReportsTheValueBytesSentLikePostData()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("kafka://broker/orders/2"), Output = new MemoryStream(), Upload = new MemoryStream("hello1"u8.ToArray()) });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedBeforeTheProduce_ReportsNoBytesSent()
    {
        ScriptedKafkaConnection connection = new(KafkaTestBytes.MetadataResponse(1, 29, [(1, "broker", 9092)]));
        TransferResult result = await new KafkaProtocolHandler(new ScriptedKafkaConnector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("kafka://broker/orders/2"), Output = new MemoryStream(), PostData = "hello1"u8.ToArray() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    private static ValueTask<TransferResult> RunAsync(TransferContext context)
    {
        ScriptedKafkaConnection connection = new(KafkaTestBytes.MetadataLeader(1, "broker", 9092), KafkaTestBytes.ProduceResponse(2, MessageTooLarge));
        return new KafkaProtocolHandler(new ScriptedKafkaConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);
    }
}

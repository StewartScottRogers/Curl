using System.Text;
using Curl.Extended.Protocol.Kafka.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>
/// Checks a consume of a partition whose oldest records have been deleted, against the protocol guide's ListOffsets API
/// (ADR-1885).
/// </summary>
[TestClass]
public sealed class KafkaEarliestOffsetTests
{
    private const short OffsetOutOfRange = 1;

    private static readonly byte[] Leader = KafkaTestBytes.MetadataLeader(1, "broker", 9092);

    [TestMethod]
    public async Task ExecuteAsync_NoOffsetAndTrimmedPartition_ConsumesFromTheEarliestOffset()
    {
        byte[] batch = KafkaTestBytes.Batch(2, 0, 1, KafkaTestBytes.Record(0, "r3"u8.ToArray()));
        ScriptedKafkaConnection connection = new(
            Leader,
            KafkaTestBytes.FetchResponse(2, OffsetOutOfRange, -1, null),
            KafkaTestBytes.ListOffsetsResponse(3, 0, 2),
            KafkaTestBytes.FetchResponse(4, 0, 3, batch));
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "kafka://broker/rl", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("r3\n", Encoding.UTF8.GetString(output.ToArray()));
        CollectionAssert.AreEqual(KafkaRequests.EarliestOffset(3, "rl", 0), connection.Writes[2]);
        CollectionAssert.AreEqual(KafkaRequests.Fetch(4, "rl", 0, 2), connection.Writes[3]);
    }

    [TestMethod]
    public void EarliestOffset_IsListOffsetsVersion1AskingForTimestampMinus2()
    {
        byte[] expected = KafkaTestBytes.Framed(new KafkaWriter()
            .Int16(2).Int16(1).Int32(7).String("curl")
            .Int32(-1)
            .Int32(1).String("rl")
            .Int32(1).Int32(3).Int64(-2));

        CollectionAssert.AreEqual(expected, KafkaRequests.EarliestOffset(7, "rl", 3));
    }

    [TestMethod]
    public async Task ExecuteAsync_OffsetNamedInTheUrlAndOutOfRange_EndsWithWeirdServerReplyWithoutAsking()
    {
        ScriptedKafkaConnection connection = new(Leader, KafkaTestBytes.FetchResponse(2, OffsetOutOfRange, -1, null));

        TransferResult result = await ExecuteAsync(connection, "kafka://broker/rl?offset=0", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(2, connection.Writes.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_EarliestOffsetIsStillZero_EndsWithTheFetchError()
    {
        ScriptedKafkaConnection connection = new(Leader, KafkaTestBytes.FetchResponse(2, OffsetOutOfRange, -1, null), KafkaTestBytes.ListOffsetsResponse(3, 0, 0));

        TransferResult result = await ExecuteAsync(connection, "kafka://broker/rl", new MemoryStream());

        Assert.AreEqual("Kafka broker answered error 1 (OFFSET_OUT_OF_RANGE) for topic rl partition 0", result.ErrorMessage);
        Assert.AreEqual(3, connection.Writes.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListOffsetsRefused_EndsWithWeirdServerReplyNamingItsError()
    {
        ScriptedKafkaConnection connection = new(Leader, KafkaTestBytes.FetchResponse(2, OffsetOutOfRange, -1, null), KafkaTestBytes.ListOffsetsResponse(3, 29, -1));

        TransferResult result = await ExecuteAsync(connection, "kafka://broker/rl", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Kafka broker answered error 29 (TOPIC_AUTHORIZATION_FAILED) for topic rl partition 0", result.ErrorMessage);
    }

    private static async Task<TransferResult> ExecuteAsync(ScriptedKafkaConnection connection, string url, Stream output)
    {
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = output };
        return await new KafkaProtocolHandler(new ScriptedKafkaConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);
    }
}

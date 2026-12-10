using Curl.Extended.Protocol.Mqtt5.Packets;
using Curl.Protocol.Abstractions;
using static Curl.Extended.Protocol.Mqtt5.Client.Mqtt5ProtocolHandlerTests;

namespace Curl.Extended.Protocol.Mqtt5.Client;

/// <summary>EXT-194: a publish the broker refuses must fail, so it publishes at QoS 1 and reads the PUBACK.</summary>
[TestClass]
public sealed class FitnessExt194Tests
{
    [TestMethod]
    public async Task Publish_IsSentAtQos1WithAPacketIdentifier()
    {
        ScriptedMqtt5Connection connection = new([.. ConnAck(), .. PubAck()]);

        await RunAsync(connection);

        var publish = (Mqtt5Publish)Mqtt5PacketReader.Read(connection.Writes[1]);
        Assert.AreEqual(Mqtt5QualityOfService.AtLeastOnce, publish.QualityOfService);
        Assert.AreEqual(Mqtt5ClientFlow.PublishPacketIdentifier, publish.PacketIdentifier);
    }

    [TestMethod]
    public async Task Publish_PubAckNotAuthorized_EndsWithWeirdServerReplyNamingReasonCode0x87AndSendsNoDisconnect()
    {
        ScriptedMqtt5Connection connection = new([.. ConnAck(), .. PubAck(Mqtt5ReasonCode.NotAuthorized)]);

        Mqtt5ClientException failure = await Assert.ThrowsExactlyAsync<Mqtt5ClientException>(async () => await RunAsync(connection));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
        Assert.AreEqual("MQTT 5 PUBACK reason code 0x87 NotAuthorized", failure.Message);
        Assert.HasCount(2, connection.Writes);
    }

    [TestMethod]
    public async Task Publish_PubAckWithNoMatchingNoSubscribers_StillSucceedsAndDisconnects()
    {
        ScriptedMqtt5Connection connection = new([.. ConnAck(), .. PubAck(Mqtt5ReasonCode.NoMatchingSubscribers)]);

        await RunAsync(connection);

        Assert.HasCount(3, connection.Writes);
    }

    [TestMethod]
    public async Task Publish_AnswerOtherThanPubAck_EndsWithWeirdServerReply()
    {
        ScriptedMqtt5Connection connection = new([.. ConnAck(), .. SubAck(Mqtt5ReasonCode.GrantedQos0)]);

        Mqtt5ClientException failure = await Assert.ThrowsExactlyAsync<Mqtt5ClientException>(async () => await RunAsync(connection));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
    }

    [TestMethod]
    public async Task Publish_ConnAckMaximumQos0_IsSentAtQos0WithNoPubAckAwaited()
    {
        byte[] connAck = new Mqtt5ConnAck { Properties = [Mqtt5Property.FromInteger(Mqtt5PropertyIdentifier.MaximumQos, 0)] }.ToBytes();
        ScriptedMqtt5Connection connection = new(connAck);

        await RunAsync(connection);

        var publish = (Mqtt5Publish)Mqtt5PacketReader.Read(connection.Writes[1]);
        Assert.AreEqual(Mqtt5QualityOfService.AtMostOnce, publish.QualityOfService);
        Assert.HasCount(3, connection.Writes);
    }

    private static ValueTask RunAsync(ScriptedMqtt5Connection connection) =>
        new Mqtt5ClientFlow(connection, new MemoryStream(), NoTransferProgress.Instance, TimeProvider.System, CancellationToken.None)
            .RunAsync(new Mqtt5Connect { ClientIdentifier = "c" }, "ro/a", "refused"u8.ToArray());
}


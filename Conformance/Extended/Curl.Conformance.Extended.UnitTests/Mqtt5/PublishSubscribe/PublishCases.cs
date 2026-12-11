using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Mqtt5;
using Curl.Conformance.Extended.Mqtt5.Connack;
using Curl.Conformance.Extended.Mqtt5.PublishSubscribe;

namespace Curl.Conformance.Extended.UnitTests.Mqtt5.PublishSubscribe;

/// <summary>
/// The PUBLISH curl sends with <c>-d</c> (OASIS MQTT Version 5.0 sections 3.3, 4.3.1 and 4.7, BL-4485): QoS 1 with a Packet Identifier (EXT-194), no DUP,
/// no RETAIN, no properties, the wait for the PUBACK that fails a refused publish, and a topic name with a wildcard refused.
/// </summary>
[TestClass]
public sealed class PublishCases
{
    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT-3.3.1-1")]
    [SpecRequirement("Mqtt5:MQTT-3.3.1-2")]
    [SpecRequirement("Mqtt5:MQTT-4.3.2-1")]
    [SpecRequirement("Mqtt5:MQTT-4.3.2-2")]
    [SpecRequirement("Mqtt5:MQTT-3.3.2-1")]
    [SpecRequirement("Mqtt5:MQTT-3.3.2-8")]
    [SpecRequirement("Mqtt5:MQTT-3.3.2-9")]
    [SpecRequirement("Mqtt5:MQTT-3.3.4-6")]
    [SpecRequirement("Mqtt5:MQTT-3.3.4-7")]
    public async Task Publish_SendsQos1WithNoDupRetainOrPropertiesThenDisconnects()
    {
        (CurlRunResult result, Mqtt5ReferenceBroker broker) = await PublishSubscribeRun.RunAsync(
            new Dictionary<int, Func<Mqtt5WirePacket, byte[]>>(), null, "-d", "hi", "mqtt5://localhost/a/b");

        PublishSubscribeRun.AssertSucceeded(result, string.Empty);
        CollectionAssert.AreEqual(new[] { Mqtt5WirePacket.Connect, Mqtt5WirePacket.Publish, Mqtt5WirePacket.Disconnect }, PublishSubscribeRun.TypesOf(broker));
        byte[] publish = Mqtt5PublishSubscribeBytes.Publish(1, 1, "a/b", "hi"u8.ToArray());
        CollectionAssert.AreEqual((byte[])[.. publish, .. PublishSubscribeRun.NormalDisconnect], result.Exchanges.Single().ClientBytes[^(publish.Length + 2)..]);
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT5-4.3.1-1")]
    [DataRow((byte)0x00)]
    [DataRow((byte)0x10)]
    public async Task Publish_Qos1AnsweredWithASuccessPuback_Exits0(byte reasonCode)
    {
        Dictionary<int, Func<Mqtt5WirePacket, byte[]>> responders = new()
        {
            [Mqtt5WirePacket.Publish] = _ => Mqtt5PublishSubscribeBytes.PubAck(1, reasonCode),
        };
        (CurlRunResult result, Mqtt5ReferenceBroker broker) = await PublishSubscribeRun.RunAsync(responders, null, "-d", "hi", "mqtt5://localhost/t");

        PublishSubscribeRun.AssertSucceeded(result, string.Empty);
        CollectionAssert.AreEqual(new[] { Mqtt5WirePacket.Connect, Mqtt5WirePacket.Publish, Mqtt5WirePacket.Disconnect }, PublishSubscribeRun.TypesOf(broker));
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT-4.3.2-3")]
    [SpecRequirement("Mqtt5:MQTT-4.4.0-2")]
    [DataRow((byte)0x80, "UnspecifiedError")]
    [DataRow((byte)0x83, "ImplementationSpecificError")]
    [DataRow((byte)0x87, "NotAuthorized")]
    [DataRow((byte)0x90, "TopicNameInvalid")]
    [DataRow((byte)0x91, "PacketIdentifierInUse")]
    [DataRow((byte)0x97, "QuotaExceeded")]
    [DataRow((byte)0x99, "PayloadFormatInvalid")]
    public async Task Publish_Qos1AnsweredWithAFailurePuback_ExitsNonZeroNamingTheReasonCode(byte reasonCode, string name)
    {
        Dictionary<int, Func<Mqtt5WirePacket, byte[]>> responders = new()
        {
            [Mqtt5WirePacket.Publish] = _ => Mqtt5PublishSubscribeBytes.PubAck(1, reasonCode),
        };
        (CurlRunResult result, _) = await PublishSubscribeRun.RunAsync(responders, null, "-d", "hi", "mqtt5://localhost/t");

        PublishSubscribeRun.AssertFailed(result, 8, $"MQTT 5 PUBACK reason code 0x{reasonCode:X2} {name}");
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT5-4.3.1-1")]
    [SpecRequirement("Mqtt5:MQTT-4.3.1-1")]
    [SpecRequirement("Mqtt5:MQTT-2.2.1-2")]
    public async Task Publish_ConnAckMaximumQos0_SendsQos0WithNoPacketIdentifierAndWaitsForNoPuback()
    {
        byte[] connAck = Mqtt5ConnAckBytes.Build(0, 0, Mqtt5ConnAckBytes.ByteProperty(Mqtt5ConnAckBytes.MaximumQos, 0));
        Dictionary<int, Func<Mqtt5WirePacket, byte[]>> responders = new()
        {
            [Mqtt5WirePacket.Publish] = _ => Mqtt5PublishSubscribeBytes.PubAck(1, 0x87),
        };
        (CurlRunResult result, Mqtt5ReferenceBroker broker) = await PublishSubscribeRun.RunAsync(responders, connAck, "-d", "hi", "mqtt5://localhost/t");

        PublishSubscribeRun.AssertSucceeded(result, string.Empty);
        CollectionAssert.AreEqual(new[] { Mqtt5WirePacket.Connect, Mqtt5WirePacket.Publish, Mqtt5WirePacket.Disconnect }, PublishSubscribeRun.TypesOf(broker));
        Mqtt5WirePacket publish = broker.ReceivedPackets[1];
        CollectionAssert.AreEqual(Mqtt5PublishSubscribeBytes.Publish(0, 0, "t", "hi"u8.ToArray()), Mqtt5WirePacket.Frame(publish.FirstByte, publish.Body));
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT-3.3.2-2")]
    [SpecRequirement("Mqtt5:MQTT-4.7.0-1")]
    [DataRow("a/+", "a/+")]
    [DataRow("a/%23", "a/#")]
    [DataRow("%2B", "+")]
    public async Task Publish_WildcardInTheTopicName_IsRefusedBeforeAnyPacketWithExit3(string urlTopic, string topic)
    {
        (CurlRunResult result, Mqtt5ReferenceBroker broker) = await PublishSubscribeRun.RunAsync(
            new Dictionary<int, Func<Mqtt5WirePacket, byte[]>>(), null, "-d", "hi", $"mqtt5://localhost/{urlTopic}");

        PublishSubscribeRun.AssertFailed(result, 3, $"Invalid MQTT 5 topic: \"{topic}\" is not a topic name: empty or holds a wildcard.");
        Assert.IsEmpty(broker.ReceivedPackets);
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT-4.7.3-1")]
    public async Task Publish_EmptyTopic_IsRefusedBeforeAnyPacketWithExit3()
    {
        (CurlRunResult result, Mqtt5ReferenceBroker broker) = await PublishSubscribeRun.RunAsync(
            new Dictionary<int, Func<Mqtt5WirePacket, byte[]>>(), null, "-d", "hi", "mqtt5://localhost/");

        Assert.AreEqual(3, result.ExitCode);
        Assert.IsEmpty(broker.ReceivedPackets);
    }
}

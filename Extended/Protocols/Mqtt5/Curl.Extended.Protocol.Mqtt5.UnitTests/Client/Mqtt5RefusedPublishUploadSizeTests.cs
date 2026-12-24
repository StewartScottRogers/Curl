using Curl.Extended.Protocol.Mqtt5.Packets;
using Curl.Protocol.Abstractions;
using static Curl.Extended.Protocol.Mqtt5.Client.Mqtt5ProtocolHandlerTests;

namespace Curl.Extended.Protocol.Mqtt5.Client;

/// <summary>EXT-198 (BL-6715, ADR-1610): a refused MQTT 5 publish reports the payload bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>, and a publish the client refused before sending reports none.</summary>
[TestClass]
public sealed class Mqtt5RefusedPublishUploadSizeTests
{
    [TestMethod]
    public async Task ExecuteAsync_PostDataRefusedByPubAck_ReportsThePayloadBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("mqtt5://broker/ro/a"), Output = new MemoryStream(), PostData = "hello1"u8.ToArray() }, [.. ConnAck(), .. PubAck(Mqtt5ReasonCode.NotAuthorized)]);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadRefusedByPubAck_ReportsThePayloadBytesSentLikePostData()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("mqtt5://broker/ro/a"), Output = new MemoryStream(), Upload = new MemoryStream("hello1"u8.ToArray()) }, [.. ConnAck(), .. PubAck(Mqtt5ReasonCode.NotAuthorized)]);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOverTheMaximumPacketSize_ReportsNoBytesSent()
    {
        byte[] connAck = new Mqtt5ConnAck { Properties = [Mqtt5Property.FromInteger(Mqtt5PropertyIdentifier.MaximumPacketSize, 16)] }.ToBytes();

        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("mqtt5://broker/t"), Output = new MemoryStream(), Upload = new MemoryStream(new byte[5000]) }, connAck);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task WebSocket_UploadRefusedByPubAck_ReportsThePayloadBytesSent()
    {
        byte[] accepted = System.Text.Encoding.ASCII.GetBytes(
            "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
            "Sec-WebSocket-Accept: " + WebSocket.ScriptedWebSocketRandomSource.SampleAccept + "\r\nSec-WebSocket-Protocol: mqtt\r\n\r\n");
        byte[] connAck = ConnAck();
        byte[] pubAck = PubAck(Mqtt5ReasonCode.NotAuthorized);
        ScriptedMqtt5Connection connection = new([.. accepted, 0x82, (byte)(connAck.Length + pubAck.Length), .. connAck, .. pubAck]);
        TransferContext context = new() { Url = CurlUrl.Parse("mqtt5+ws://broker/t"), Output = new MemoryStream(), Upload = new MemoryStream("hello1"u8.ToArray()) };

        TransferResult result = await new WebSocket.Mqtt5WebSocketProtocolHandler(
            new ScriptedMqtt5Connector(ConnectResult.Connected(connection)),
            new WebSocket.ScriptedWebSocketRandomSource(WebSocket.ScriptedWebSocketRandomSource.SampleNonce),
            () => "ABCDEFGH").ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
    }

    private static ValueTask<TransferResult> RunAsync(TransferContext context, byte[] serverBytes) =>
        new Mqtt5ProtocolHandler(new ScriptedMqtt5Connector(ConnectResult.Connected(new ScriptedMqtt5Connection(serverBytes))), () => "ABCDEFGH").ExecuteAsync(context);
}

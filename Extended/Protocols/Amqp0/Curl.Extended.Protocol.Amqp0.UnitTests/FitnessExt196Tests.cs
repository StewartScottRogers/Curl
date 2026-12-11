using Curl.Extended.Protocol.Amqp0.Client;
using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0;

/// <summary>EXT-196 (fitness review 2026-12-10T1200): an amqp:// publish is sent persistent, delivery-mode 2.</summary>
[TestClass]
public sealed class FitnessExt196Tests
{
    [TestMethod]
    public async Task ExecuteAsync_Publish_SendsTheContentHeaderWithDeliveryModeTwo()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Confirmed(), .. Closes()]);

        TransferResult result = await new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), PostData = "hi"u8.ToArray() });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        List<Amqp0Frame> published = Frames(connection.Writes[7]);
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(published[0]));
        Assert.AreEqual((byte)2, Amqp0ContentHeader.Read(published[1].Payload).Properties.DeliveryMode);
    }

    private static byte[] Opened() =>
    [
        .. Frame(new Amqp0ConnectionStart(0, 9, Amqp0FieldTable.Empty, "PLAIN AMQPLAIN", "en_US")),
        .. Frame(new Amqp0ConnectionTune(0, 0, 60)),
        .. Frame(new Amqp0ConnectionOpenOk()),
        .. Frame(new Amqp0ChannelOpenOk(), 1),
        .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1),
    ];

    private static byte[] Confirmed() => [.. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicAck(1, false), 1)];

    private static byte[] Closes() => [.. Frame(new Amqp0ChannelCloseOk(), 1), .. Frame(new Amqp0ConnectionCloseOk())];

    private static byte[] Frame(Amqp0Method method, ushort channel = 0) => method.ToFrame(channel).ToBytes();

    private static List<Amqp0Frame> Frames(byte[] written)
    {
        List<Amqp0Frame> frames = [];
        int offset = 0;
        while (Amqp0Frame.TryRead(written.AsSpan(offset), 0, out Amqp0Frame? frame, out int consumed))
        {
            frames.Add(frame!);
            offset += consumed;
        }

        return frames;
    }
}

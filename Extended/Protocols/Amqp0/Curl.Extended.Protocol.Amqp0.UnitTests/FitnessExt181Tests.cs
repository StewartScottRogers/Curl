using Curl.Extended.Protocol.Amqp0.Client;
using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0;

/// <summary>EXT-181 (fitness review 2026-12-08T2149, ADR-1568): an amqp:// publish the broker refuses is no longer reported as a success.</summary>
[TestClass]
public sealed class FitnessExt181Tests
{
    [TestMethod]
    public async Task ExecuteAsync_BrokerNacksThePublish_EndsWithSendErrorNamingTheRefusal()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicNack(1, false, false), 1), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(Amqp0ClientMessages.PublishRefused, result.ErrorMessage);
        StringAssert.Contains(result.ErrorMessage, "refused the message");
    }

    [TestMethod]
    public async Task ExecuteAsync_Publish_PutsTheChannelInConfirmModeBeforePublishing()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Confirmed(1, multiple: false), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new Amqp0ConfirmSelect(), Amqp0MethodReader.Read(Frames(connection.Writes[6]).Single()));
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(Frames(connection.Writes[7])[0]));
    }

    [TestMethod]
    public async Task ExecuteAsync_AckForAnotherTagIsSkippedUntilTheOneForTheMessage_Succeeds()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicAck(7, false), 1), .. Frame(new Amqp0BasicAck(1, false), 1), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NackForAnotherTagIsSkippedUntilTheAck_Succeeds()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicNack(7, false, false), 1), .. Frame(new Amqp0BasicAck(1, false), 1), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MultipleAckPastTheMessage_Succeeds()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Confirmed(5, multiple: true), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MultipleNackPastTheMessage_EndsWithSendError()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicNack(3, true, false), 1), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChannelClosedWhileAwaitingTheConfirm_EndsWithTheServersClose()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0ChannelClose(406, "PRECONDITION_FAILED", 0, 0), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "channel.close");
    }

    [TestMethod]
    public async Task ExecuteAsync_OtherMethodWhileAwaitingTheConfirm_EndsWithWeirdServerReply()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicGetEmpty(), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: unexpected AMQP method 60.72", result.ErrorMessage);
    }

    private static ValueTask<TransferResult> PublishAsync(ScriptedAmqp0Connection connection) =>
        new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), PostData = "hi"u8.ToArray() });

    private static byte[] Opened() =>
    [
        .. Frame(new Amqp0ConnectionStart(0, 9, Amqp0FieldTable.Empty, "PLAIN AMQPLAIN", "en_US")),
        .. Frame(new Amqp0ConnectionTune(0, 0, 60)),
        .. Frame(new Amqp0ConnectionOpenOk()),
        .. Frame(new Amqp0ChannelOpenOk(), 1),
        .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1),
    ];

    private static byte[] Confirmed(ulong tag, bool multiple) => [.. Frame(new Amqp0ConfirmSelectOk(), 1), .. Frame(new Amqp0BasicAck(tag, multiple), 1)];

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

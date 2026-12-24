using System.Net;
using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

[TestClass]
public sealed class Amqp0ProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ServerTextWithAControlCharacter_IsEscapedInTheMessage()
    {
        ScriptedAmqp0Connection connection = new(Frame(Start("EX\u001bTERNAL\n")));

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual("AMQP server offers no mechanism this client can use (it offers \"EX\\x1BTERNAL\\x0A\")", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoBody_NegotiatesDeclaresGetsAndCloses()
    {
        byte[] body = [.. Enumerable.Range(0, 6000).Select(i => (byte)i)];
        byte[] server =
        [
            .. Handshake(channelMax: 100, frameMax: 0),
            .. Frame(new Amqp0BasicGetOk(1, false, string.Empty, "q", 0), 1),
            .. Amqp0Frame.Heartbeat.ToBytes(),
            .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, body, 0).SelectMany(frame => frame.ToBytes()),
            .. Closes(),
        ];
        ScriptedAmqp0Connection connection = new(server.Chunk(4000).ToArray());
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "amqp://broker//q", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(6000L, result.BytesTransferred);
        CollectionAssert.AreEqual(body, output.ToArray());
        Assert.HasCount(10, connection.Writes);
        CollectionAssert.AreEqual("AMQP\0\0\u0009\u0001"u8.ToArray(), connection.Writes[0]);
        var startOk = (Amqp0ConnectionStartOk)Method(connection.Writes[1]);
        Assert.AreEqual("PLAIN", startOk.Mechanism);
        CollectionAssert.AreEqual("\0guest\0guest"u8.ToArray(), startOk.Response);
        Assert.AreEqual("en_US", startOk.Locale);
        Assert.IsNotNull(startOk.ClientProperties.Find("product"));
        Assert.AreEqual(new Amqp0ConnectionTuneOk(100, 131072, 0), Method(connection.Writes[2]));
        Assert.AreEqual(new Amqp0ConnectionOpen("/"), Method(connection.Writes[3]));
        Assert.AreEqual(new Amqp0ChannelOpen(), Method(connection.Writes[4], 1));
        var declare = (Amqp0QueueDeclare)Method(connection.Writes[5], 1);
        Assert.AreEqual("q", declare.Queue);
        Assert.IsTrue(declare.Passive);
        Assert.IsFalse(declare.Durable);
        Assert.AreEqual(new Amqp0BasicGet("q", NoAck: false), Method(connection.Writes[6], 1));
        Assert.AreEqual(new Amqp0BasicAck(1, Multiple: false), Method(connection.Writes[7], 1));
        Assert.AreEqual(new Amqp0ChannelClose(200, "Goodbye", 0, 0), Method(connection.Writes[8], 1));
        Assert.AreEqual(new Amqp0ConnectionClose(200, "Goodbye", 0, 0), Method(connection.Writes[9]));
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_Body_PublishesToDefaultExchangeSplitAtFrameMax()
    {
        byte[] body = [.. Enumerable.Repeat((byte)'x', 5000)];
        ScriptedAmqp0Connection connection = new([.. Handshake(channelMax: 0, frameMax: 4096), .. Confirmed(), .. Closes()]);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("amqp://broker/%2Fprod/jobs"),
            Output = new MemoryStream(),
            PostData = body,
            Credentials = new NetworkCredential("user", "pw"),
        };

        TransferResult result = await new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual("\0user\0pw"u8.ToArray(), ((Amqp0ConnectionStartOk)Method(connection.Writes[1])).Response);
        Assert.AreEqual(new Amqp0ConnectionTuneOk(2047, 4096, 0), Method(connection.Writes[2]));
        Assert.AreEqual(new Amqp0ConnectionOpen("/prod"), Method(connection.Writes[3]));
        List<Amqp0Frame> published = Frames(connection.Writes[7]);
        Assert.HasCount(4, published);
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "jobs"), Amqp0MethodReader.Read(published[0]));
        Assert.AreEqual(5000UL, Amqp0ContentHeader.Read(published[1].Payload).BodySize);
        Assert.HasCount(4088, published[2].Payload);
        Assert.HasCount(912, published[3].Payload);
        Assert.IsTrue(published.TrueForAll(frame => frame.Channel == 1));
    }

    [TestMethod]
    public async Task ExecuteAsync_BasicReturnAfterPublish_SkipsTheReturnedMessageAndClosesWith200()
    {
        byte[] returned =
        [
            .. Frame(new Amqp0BasicReturn(312, "NO_ROUTE", string.Empty, "q"), 1),
            .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "hi"u8.ToArray(), 4096).SelectMany(frame => frame.ToBytes()),
        ];
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Frame(new Amqp0ConfirmSelectOk(), 1), .. returned, .. Frame(new Amqp0BasicAck(1, false), 1), .. Closes()]);
        MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = output, PostData = "hi"u8.ToArray() };

        TransferResult result = await new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, output.Length);
        Assert.AreEqual(new Amqp0ChannelClose(200, "Goodbye", 0, 0), Method(connection.Writes[8], 1));
        Assert.AreEqual(new Amqp0ConnectionClose(200, "Goodbye", 0, 0), Method(connection.Writes[9]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChannelFlowBeforeDeclareOk_IsAnsweredWithFlowOkAndPublishes()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ChannelFlow(true), 1), .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1), .. Confirmed(), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new Amqp0ChannelFlowOk(true), Method(connection.Writes[6], 1));
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(Frames(connection.Writes[8])[0]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChannelFlowInactive_PublishesOnlyAfterFlowIsActiveAgain()
    {
        ScriptedAmqp0Connection connection = new(
        [
            .. Opened(), .. Frame(new Amqp0ChannelFlow(false), 1), .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1),
            .. Frame(new Amqp0ChannelFlow(true), 1), .. Confirmed(), .. Closes(),
        ]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new Amqp0ChannelFlowOk(false), Method(connection.Writes[6], 1));
        Assert.AreEqual(new Amqp0ChannelFlowOk(true), Method(connection.Writes[7], 1));
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(Frames(connection.Writes[9])[0]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChannelCloseWhileFlowIsInactive_EndsWithWeirdServerReplyWithoutPublishing()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Opened(), .. Frame(new Amqp0ChannelFlow(false), 1), .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1), .. Frame(new Amqp0ChannelClose(406, "PRECONDITION_FAILED", 0, 0), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(new Amqp0ChannelCloseOk(), Method(connection.Writes[7], 1));
    }

    [TestMethod]
    public async Task ExecuteAsync_OtherMethodWhileFlowIsInactive_EndsWithWeirdServerReplyWithoutPublishing()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ChannelFlow(false), 1), .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1), .. Frame(new Amqp0BasicGetEmpty(), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.HasCount(7, connection.Writes);
    }

    [TestMethod]
    public async Task ExecuteAsync_GetEmpty_EndsAsEmptyTransfer()
    {
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Frame(new Amqp0BasicGetEmpty(), 1), .. Closes()]);
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.BytesTransferred);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionCloseAccessRefused_EndsWithLoginDeniedNamingReply()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Frame(Start("AMQPLAIN PLAIN")), .. Frame(new Amqp0ConnectionClose(403, "ACCESS_REFUSED - Login was refused", 10, 11))]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("AMQP server sent connection.close: reply code 403, ACCESS_REFUSED - Login was refused", result.ErrorMessage);
        Assert.AreEqual(new Amqp0ConnectionCloseOk(), Method(connection.Writes[^1]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChannelClose_EndsWithWeirdServerReplyNamingReply()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Frame(Start("PLAIN")), .. Frame(new Amqp0ConnectionTune(0, 0, 0)), .. Frame(new Amqp0ConnectionOpenOk()), .. Frame(new Amqp0ChannelOpenOk(), 1),
             .. Frame(new Amqp0ChannelClose(406, "PRECONDITION_FAILED - inequivalent arg 'durable'", 50, 10), 1)]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("AMQP server sent channel.close: reply code 406, PRECONDITION_FAILED - inequivalent arg 'durable'", result.ErrorMessage);
        Assert.AreEqual(new Amqp0ChannelCloseOk(), Method(connection.Writes[^1], 1));
    }

    [TestMethod]
    public async Task ExecuteAsync_CloseOkCannotBeSent_StillReportsServerClose()
    {
        ScriptedAmqp0Connection connection = new([.. Frame(new Amqp0ConnectionClose(320, "CONNECTION_FORCED", 0, 0))]) { FailsWritesAfter = 1 };

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("AMQP server sent connection.close: reply code 320, CONNECTION_FORCED", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoUsableMechanism_EndsWithLoginDenied()
    {
        ScriptedAmqp0Connection connection = new(Frame(Start("EXTERNAL CRAM-MD5")));

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("AMQP server offers no mechanism this client can use (it offers \"EXTERNAL CRAM-MD5\")", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_UnexpectedMethodForStart_EndsWithWeirdServerReply()
    {
        ScriptedAmqp0Connection connection = new(Frame(new Amqp0ConnectionOpenOk()));

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: unexpected AMQP method 10.41", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_UnexpectedMethodForGet_EndsWithWeirdServerReply()
    {
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1)]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: unexpected AMQP method 50.11", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_BadFrameEnd_EndsWithWeirdServerReplyNamingFrameError()
    {
        byte[] frame = Frame(Start("PLAIN"));
        frame[^1] = 0x00;

        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection(frame), "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 501 A frame ends with 0x00, not frame-end 0xCE.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_BadFrameEnd_SendsConnectionClose501OnChannelZero()
    {
        byte[] frame = Frame(Start("PLAIN"));
        frame[^1] = 0x00;
        ScriptedAmqp0Connection connection = new(frame);

        await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.HasCount(2, connection.Writes);
        Assert.AreEqual(new Amqp0ConnectionClose(501, "FrameError", 0, 0), Method(connection.Writes[1]));
    }

    [TestMethod]
    public async Task ExecuteAsync_BadFrameEndAndCloseCannotBeSent_StillEndsWithFrameError()
    {
        byte[] frame = Frame(Start("PLAIN"));
        frame[^1] = 0x00;
        ScriptedAmqp0Connection connection = new(frame) { FailsWritesAfter = 1 };

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 501 A frame ends with 0x00, not frame-end 0xCE.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerAnswersOtherProtocolHeader_EndsWithFrameError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection("AMQP\0\0\u0009\u0000"u8.ToArray()), "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 501 The peer answered with protocol header 414D515000000900, not AMQP 0-9-1.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerEchoesProtocolHeader_EndsWithFrameError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection("AMQP\0\0\u0009\u0001"u8.ToArray()), "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 501 The peer answered with protocol header AMQP 0-9-1 instead of connection.start.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_PeerClosesFirst_EndsWithRecvError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection(), "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Connection disconnected", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReadFails_EndsWithRecvError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection { FailsReads = true }, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Failure when receiving data from the peer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_WriteFails_EndsWithSendError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedAmqp0Connection { FailsWritesAfter = 0 }, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Failed sending data to the peer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputUnwritable_EndsWithWriteError()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(1, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "abc"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes())]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new UnwritableOutputStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 3 returned 0", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputUnwritable_RejectsTheDeliveryWithRequeueSoTheMessageIsNotLost_Ext204()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(9, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "abc"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes())]);

        _ = await ExecuteAsync(connection, "amqp://broker/v/q", new UnwritableOutputStream());

        Assert.AreEqual(new Amqp0BasicGet("q", NoAck: false), Method(connection.Writes[6], 1));
        Assert.AreEqual(new Amqp0BasicReject(9, Requeue: true), Method(connection.Writes[7], 1));
        Assert.IsFalse(connection.Writes.Any(write => write.Length > 8 && write[0] == 1 && Amqp0MethodReader.Read(Frames(write)[0]) is Amqp0BasicAck));
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputFailsAtFlush_RejectsTheDeliveryWithRequeueSoTheMessageIsNotLost_Ext217()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(9, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "abc"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes())]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new UnflushableOutputStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(new Amqp0BasicReject(9, Requeue: true), Method(connection.Writes[7], 1));
        Assert.IsFalse(connection.Writes.Any(write => write.Length > 8 && write[0] == 1 && Amqp0MethodReader.Read(Frames(write)[0]) is Amqp0BasicAck));
    }

    [TestMethod]
    [DataRow("amqp://broker/v/q", false, 5672)]
    [DataRow("amqps://broker/v/q", true, 5671)]
    [DataRow("AMQPS://broker:9999/v/q", true, 9999)]
    [DataRow("amqp://broker:0/v/q", false, 0)]
    [DataRow("amqps://broker:0/v/q", true, 0)]
    public async Task ExecuteAsync_Scheme_ConnectsWithTlsAndPortFromConnector(string url, bool useTls, int port)
    {
        ScriptedAmqp0Connector connector = new(ConnectResult.Refused("Failed to connect"));

        TransferResult result = await new Amqp0ProtocolHandler(connector).ExecuteAsync(Context(url, new MemoryStream()));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsConnectionRefused);
        Assert.AreEqual("broker", connector.Target!.Host);
        Assert.AreEqual(port, connector.Target.Port);
        Assert.AreEqual(useTls, connector.Target.UseTls);
    }

    [TestMethod]
    public async Task ExecuteAsync_Amqps_RunsTheSameFlowOverTheConnectorsTlsConnection()
    {
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Frame(new Amqp0BasicGetEmpty(), 1), .. Closes()]);
        ScriptedAmqp0Connector connector = new(ConnectResult.Connected(connection));

        TransferResult result = await new Amqp0ProtocolHandler(connector).ExecuteAsync(Context("amqps://broker/v/q", new MemoryStream()));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(connector.Target!.UseTls);
        Assert.HasCount(9, connection.Writes);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoQueue_EndsWithUrlMalformatBeforeConnecting()
    {
        ScriptedAmqp0Connector connector = new(ConnectResult.Refused("x"));

        TransferResult result = await new Amqp0ProtocolHandler(connector).ExecuteAsync(Context("amqp://broker/vhost", new MemoryStream()));

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual("No AMQP queue found: the URL path must be /<virtual host>/<queue>", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_NullContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Refused("x"))).ExecuteAsync(null!));

    [TestMethod]
    public void SupportedSchemes_AreAmqpAndAmqps() =>
        CollectionAssert.AreEqual(new[] { "amqp", "amqps" }, new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Refused("x"))).SupportedSchemes.ToArray());

    [TestMethod]
    public async Task ExecuteAsync_ExistingQueue_DeclaresPassivelyOnceAndPublishes()
    {
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Confirmed(), .. Closes()]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(((Amqp0QueueDeclare)Method(connection.Writes[5], 1)).Passive);
        Assert.AreEqual(1, connection.Writes.Skip(1).Count(write => Frames(write).Any(frame => frame.Type == Amqp0FrameType.Method && Amqp0MethodReader.Read(frame) is Amqp0QueueDeclare)));
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(Frames(connection.Writes[7])[0]));
    }

    [TestMethod]
    public async Task ExecuteAsync_PassiveDeclareNotFound_ReopensChannelDeclaresDurableAndPublishes()
    {
        ScriptedAmqp0Connection connection = new(
        [
            .. Opened(), .. Frame(new Amqp0ChannelClose(404, "NOT_FOUND", 0, 0), 1), .. Frame(new Amqp0ChannelOpenOk(), 1),
            .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1), .. Confirmed(), .. Closes(),
        ]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(((Amqp0QueueDeclare)Method(connection.Writes[5], 1)).Passive);
        Assert.AreEqual(new Amqp0ChannelCloseOk(), Method(connection.Writes[6], 1));
        Assert.AreEqual(new Amqp0ChannelOpen(), Method(connection.Writes[7], 1));
        var durable = (Amqp0QueueDeclare)Method(connection.Writes[8], 1);
        Assert.IsFalse(durable.Passive);
        Assert.IsTrue(durable.Durable);
        Assert.AreEqual(new Amqp0BasicPublish(string.Empty, "q"), Amqp0MethodReader.Read(Frames(connection.Writes[10])[0]));
    }

    [TestMethod]
    [DataRow((ushort)406)]
    [DataRow((ushort)403)]
    public async Task ExecuteAsync_PassiveDeclareClosedWithOtherCode_EndsWithTheServerReplyAndNeverDeclaresAgain(ushort code)
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0ChannelClose(code, "NO", 0, 0), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(code == 403 ? CurlExitCode.LoginDenied : CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "channel.close");
        StringAssert.Contains(result.ErrorMessage, code.ToString());
        Assert.HasCount(7, connection.Writes);
    }

    [TestMethod]
    public async Task ExecuteAsync_GetOfExistingQueue_NeverSendsANonPassiveDeclare()
    {
        ScriptedAmqp0Connection connection = new([.. Handshake(0, 0), .. Frame(new Amqp0BasicGetEmpty(), 1), .. Closes()]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        var declare = (Amqp0QueueDeclare)Method(connection.Writes[5], 1);
        Assert.IsTrue(declare.Passive);
        Assert.IsFalse(declare.Durable);
    }

    [TestMethod]
    public async Task ExecuteAsync_PassiveDeclareAnsweredWithAnotherMethod_EndsWithWeirdServerReply()
    {
        ScriptedAmqp0Connection connection = new([.. Opened(), .. Frame(new Amqp0BasicGetEmpty(), 1)]);

        TransferResult result = await PublishAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply: unexpected AMQP method 60.72", result.ErrorMessage);
    }

    private static Amqp0ConnectionStart Start(string mechanisms) => new(0, 9, Amqp0FieldTable.Empty, mechanisms, "en_US");

    private static byte[] Handshake(ushort channelMax, uint frameMax) =>
    [
        .. Frame(Start("PLAIN AMQPLAIN")),
        .. Frame(new Amqp0ConnectionTune(channelMax, frameMax, 60)),
        .. Frame(new Amqp0ConnectionOpenOk()),
        .. Frame(new Amqp0ChannelOpenOk(), 1),
        .. Frame(new Amqp0QueueDeclareOk("q", 0, 0), 1),
    ];

    private static byte[] Opened() =>
    [
        .. Frame(Start("PLAIN AMQPLAIN")),
        .. Frame(new Amqp0ConnectionTune(0, 0, 60)),
        .. Frame(new Amqp0ConnectionOpenOk()),
        .. Frame(new Amqp0ChannelOpenOk(), 1),
    ];

    private static ValueTask<TransferResult> PublishAsync(ScriptedAmqp0Connection connection) =>
        new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream(), PostData = "hi"u8.ToArray() });

    /// <summary>The broker putting the channel in confirm mode and acknowledging the one message published.</summary>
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

    private static Amqp0Method Method(byte[] written, ushort channel = 0)
    {
        Amqp0Frame frame = Frames(written).Single();
        Assert.AreEqual(channel, frame.Channel);
        return Amqp0MethodReader.Read(frame);
    }

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedAmqp0Connection connection, string url, Stream output) =>
        new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection))).ExecuteAsync(Context(url, output));

    private static TransferContext Context(string url, Stream output) => new() { Url = CurlUrl.Parse(url), Output = output };

    [TestMethod]
    public async Task ExecuteAsync_AcknowledgedMessage_IsDeclaredUnrepeatableSoRetryKeepsIt_Ext235()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(1, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "abc"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes()), .. Closes()]);
        DeclaredOutputStream output = new();

        await ExecuteAsync(connection, "amqp://broker/v/q", output);

        Assert.AreEqual("abc", output.Declared);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputLosesTheBodyWithoutFailingTheWrite_RejectsWithRequeueAndDoesNotAcknowledge_Ext217()
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(9, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "abc"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes())]);

        TransferResult result = await ExecuteAsync(connection, "amqp://broker/v/q", new BufferingLosingStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(new Amqp0BasicReject(9, Requeue: true), Method(connection.Writes[7], 1));
        Assert.IsFalse(connection.Writes.Any(write => write.Length > 8 && write[0] == 1 && Amqp0MethodReader.Read(Frames(write)[0]) is Amqp0BasicAck));
    }

    /// <summary>A buffered output that loses its bytes: writes and ordinary flushes succeed, only a confirming flush fails.</summary>
    private sealed class BufferingLosingStream : MemoryStream
    {
        public override Task FlushAsync(CancellationToken cancellationToken) =>
            OutputDeliveryConfirmation.IsRequested ? Task.FromException(new IOException("lost")) : Task.CompletedTask;
    }

    /// <summary>Records what was written when the bytes were declared unrepeatable (ADR-1692).</summary>
    private sealed class DeclaredOutputStream : MemoryStream
    {
        public string Declared { get; private set; } = string.Empty;

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (UnrepeatableOutput.IsDeclared)
            {
                Declared = System.Text.Encoding.UTF8.GetString(ToArray());
            }

            return Task.CompletedTask;
        }
    }

    [TestMethod]
    [DataRow(null, 1L, CurlExitCode.FilesizeExceeded)]
    [DataRow(5L, null, CurlExitCode.NotBuiltIn)]
    public async Task ExecuteAsync_ResumeOrMaxFileSize_IsNotIgnored_Ext246(long? resumeFrom, long? maxFileSize, CurlExitCode expected)
    {
        ScriptedAmqp0Connection connection = new(
            [.. Handshake(0, 0), .. Frame(new Amqp0BasicGetOk(1, false, string.Empty, "q", 0), 1),
             .. Amqp0Content.ToFrames(1, 60, Amqp0BasicProperties.None, "0123456789"u8.ToArray(), 0).SelectMany(frame => frame.ToBytes()), .. Closes()]);
        MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse("amqp://broker//q"), Output = output, ResumeFrom = resumeFrom, MaxFileSize = maxFileSize };

        TransferResult result = await new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
    }
}

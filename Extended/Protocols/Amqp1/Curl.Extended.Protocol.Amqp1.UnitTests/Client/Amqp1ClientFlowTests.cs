using System.Text;
using Curl.Extended.Protocol.Amqp1.Frames;
using Curl.Extended.Protocol.Amqp1.Types;
using Curl.Protocol.Abstractions;
using static Curl.Extended.Protocol.Amqp1.Client.Amqp1ServerBytes;

namespace Curl.Extended.Protocol.Amqp1.Client;

[TestClass]
public sealed class Amqp1ClientFlowTests
{
    [TestMethod]
    public async Task RunAsync_Body_AttachesAsSenderTransfersAndClosesOnceAccepted_Part2Section2_6_Part3Section3_4()
    {
        ScriptedAmqp1Connection connection = new([
            .. Authenticated, .. Open(), .. Begin, .. Heartbeat, .. Attach(true), .. Flow(0), .. Flow(1),
            .. Disposition(null), .. Disposition(State(Amqp1CompositeType.Received, ("section-number", 0u), ("section-offset", 0u))),
            .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi");

        Assert.IsNull(failure);
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,transfer,detach,end,close", Names(connection));
        var written = Written(connection);
        var open = written[3].Performative!;
        Assert.AreEqual("c", open["container-id"]);
        Assert.AreEqual("broker", open["hostname"]);
        Assert.AreEqual(Amqp1ClientFlow.MaxFrameSize, open["max-frame-size"]);
        var attach = written[5].Performative!;
        Assert.IsFalse((bool)attach["role"]!);
        Assert.AreEqual("q", Amqp1Composite.Read(attach["target"])["address"]);
        Assert.AreEqual(0u, attach["initial-delivery-count"]);
        Assert.IsNull(Amqp1Composite.Read(attach["source"])["address"]);
        var (transfer, payload) = written[6];
        Assert.IsFalse((bool)transfer!["more"]!);
        Assert.IsFalse((bool)transfer["settled"]!);
        var section = Amqp1MessageCodec.Read([payload]).Last();
        Assert.AreEqual(Amqp1SectionType.Data, section.Type);
        CollectionAssert.AreEqual("hi"u8.ToArray(), (byte[])section.Value!);
        Assert.IsTrue((bool)written[7].Performative!["closed"]!);
    }

    [TestMethod]
    public async Task RunAsync_Body_SendsADurableHeaderBeforeTheData_Ext196()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Flow(1), .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);

        Assert.IsNull(await RunAsync(connection, new MemoryStream(), "hi"));

        var transfer = Written(connection).First(entry => entry.Performative?.Type == Amqp1CompositeType.Transfer);
        var sections = Amqp1MessageCodec.Read([transfer.Payload]);
        Assert.HasCount(2, sections);
        Assert.AreEqual(Amqp1SectionType.Header, sections[0].Type);
        Assert.AreEqual(true, ((Amqp1Composite)sections[0].Value!)["durable"]);
        Assert.AreEqual(Amqp1SectionType.Data, sections[1].Type);
    }
    [TestMethod]
    public async Task RunAsync_BodyLargerThanPeerFrame_SplitsTransferWithMore_Part2Section2_6_14()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true, 512), .. Flow(1), .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);
        var body = new string('x', 1200);

        Assert.IsNull(await RunAsync(connection, new MemoryStream(), body));

        var transfers = Written(connection).Where(entry => entry.Performative?.Type == Amqp1CompositeType.Transfer).ToList();
        Assert.HasCount(3, transfers);
        CollectionAssert.AreEqual(new object?[] { true, true, false }, transfers.Select(entry => entry.Performative!["more"]).ToArray());
        Assert.IsTrue(transfers.All(entry => Amqp1FrameCodec.Write(Amqp1Frame.ForPerformative(0, entry.Performative!, entry.Payload)).Length <= 512));
        var section = Amqp1MessageCodec.Read(transfers.Select(entry => (ReadOnlyMemory<byte>)entry.Payload)).Last();
        Assert.AreEqual(body, Encoding.UTF8.GetString((byte[])section.Value!));
    }

    [TestMethod]
    public async Task RunAsync_MessageFillsWholeFrames_SendsNoExtraEmptyTransfer_Part2Section2_6_14()
    {
        ScriptedAmqp1Connection probe = new([.. Authenticated, .. Opened(true, 512), .. Flow(1), .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);
        Assert.IsNull(await RunAsync(probe, new MemoryStream(), new string('x', 1200)));
        int perFrame = Written(probe).First(entry => entry.Performative?.Type == Amqp1CompositeType.Transfer).Payload.Length;
        int sectionOverhead = 8 + Amqp1MessageCodec.Write([Amqp1ClientFlow.DurableHeader]).Length; // data: descriptor (3 bytes) + vbin32 constructor and length (5 bytes); plus the durable header section
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true, 512), .. Flow(1), .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);

        Assert.IsNull(await RunAsync(connection, new MemoryStream(), new string('y', (2 * perFrame) - sectionOverhead)));

        var transfers = Written(connection).Where(entry => entry.Performative?.Type == Amqp1CompositeType.Transfer).ToList();
        Assert.HasCount(2, transfers);
        CollectionAssert.AreEqual(new object?[] { true, false }, transfers.Select(entry => entry.Performative!["more"]).ToArray());
        Assert.IsTrue(transfers.All(entry => entry.Payload.Length == perFrame));
    }

    [TestMethod]
    public async Task RunAsync_NoBody_GrantsOneCreditReadsMultiFrameTransferSettlesAcceptedAndWritesData_Part2Section2_7_4()
    {
        var message = DataMessage("hello");
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([
            .. Authenticated, .. Opened(false), .. Transfer(message[..4], more: true), .. Flow(0), .. Transfer(message[4..]), .. Closed]);

        var failure = await RunAsync(connection, output);

        Assert.IsNull(failure);
        Assert.AreEqual("hello", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,flow,disposition,detach,end,close", Names(connection));
        var written = Written(connection);
        var attach = written[5].Performative!;
        Assert.IsTrue((bool)attach["role"]!);
        Assert.AreEqual("q", Amqp1Composite.Read(attach["source"])["address"]);
        Assert.IsNull(attach["initial-delivery-count"]);
        var flow = written[6].Performative!;
        Assert.AreEqual(1u, flow["link-credit"]);
        Assert.AreEqual(7u, flow["next-incoming-id"]);
        var disposition = written[7].Performative!;
        Assert.IsTrue((bool)disposition["role"]!);
        Assert.AreEqual(3u, disposition["first"]);
        Assert.IsTrue((bool)disposition["settled"]!);
        Assert.AreEqual(Amqp1CompositeType.Accepted, Amqp1Composite.Read(disposition["state"]).Type);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunAsync_NoBodyTransferAborted_DiscardsItWritesNothingAndFailsWithExit8_Part2Section2_7_5(bool isFirstFrame)
    {
        var message = DataMessage("HALF");
        MemoryStream output = new();
        byte[] started = isFirstFrame ? [] : Transfer(message, more: true);
        ScriptedAmqp1Connection connection = new([
            .. Authenticated, .. Opened(false), .. started, .. Transfer([], aborted: true), .. Transfer(DataMessage("WHOLE")), .. Closed]);

        var failure = await RunAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 1.0 sender aborted the delivery", failure.Message);
        Assert.AreEqual(0, output.Length);
        Assert.DoesNotContain("disposition", Names(connection));
    }

    [TestMethod]
    public async Task RunAsync_NoBodyTransferOnUnattachedHandle_EndsTheSessionWithUnattachedHandleAndWritesNothing_Part2Section2_7_5()
    {
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("hello"), handle: 7)]);

        var failure = await RunAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 1.0 transfer on unattached handle 7", failure.Message);
        Assert.AreEqual(0, output.Length);
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,flow,end", Names(connection));
        var error = Amqp1Composite.Read(Written(connection)[^1].Performative!["error"]);
        Assert.AreEqual(Amqp1CompositeType.Error, error.Type);
        Assert.AreEqual(new Amqp1Symbol("amqp:session:unattached-handle"), error["condition"]);
    }

    [TestMethod]
    public async Task RunAsync_NoBodyContinuationChangesTheDeliveryId_FailsWithWeirdServerReplyAndWritesNothing_Part2Section2_7_5()
    {
        var message = DataMessage("hello");
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([
            .. Authenticated, .. Opened(false), .. Transfer(message[..4], more: true, deliveryId: 0), .. Transfer(message[4..], deliveryId: 1)]);

        var failure = await RunAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 1.0 continuation transfer changed delivery-id 0 to 1", failure.Message);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task RunAsync_NoBodyContinuationOmitsTheDeliveryId_WritesTheMessage_Part2Section2_7_5()
    {
        var message = DataMessage("hello");
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([
            .. Authenticated, .. Opened(false), .. Transfer(message[..4], more: true), .. Transfer(message[4..], deliveryId: null), .. Closed]);

        Assert.IsNull(await RunAsync(connection, output));

        Assert.AreEqual("hello", Encoding.UTF8.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_NoBodyPresettledValueAndSequence_WritesTheirBodiesAndSendsNoDisposition_Part3Section3_2()
    {
        var message = Message(
            new Amqp1Section(Amqp1SectionType.Header, Amqp1Composite.Create(Amqp1CompositeType.Header, ("durable", true))),
            new Amqp1Section(Amqp1SectionType.AmqpValue, "v;"),
            new Amqp1Section(Amqp1SectionType.AmqpSequence, new List<object?> { 1, "x", null }));
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(message, settled: true), .. Closed]);

        Assert.IsNull(await RunAsync(connection, output));

        Assert.AreEqual("v;1x", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,flow,detach,end,close", Names(connection));
    }

    [TestMethod]
    [DataRow("rejected", "AMQP 1.0 message rejected: amqp:x: no")]
    [DataRow("rejected-bare", "AMQP 1.0 message rejected")]
    [DataRow("released", "AMQP 1.0 message released")]
    public async Task RunAsync_OutcomeNotAccepted_EndsWithSendErrorNamingIt(string outcome, string message)
    {
        var state = outcome switch
        {
            "rejected" => State(Amqp1CompositeType.Rejected, ("error", Error(new Amqp1Symbol("amqp:x"), "no"))),
            "rejected-bare" => State(Amqp1CompositeType.Rejected),
            _ => State(Amqp1CompositeType.Released),
        };
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Flow(1), .. Disposition(state)]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.SendError, failure!.ExitCode);
        Assert.AreEqual(message, failure.Message);
    }

    [TestMethod]
    public async Task RunAsync_DetachErrorWithControlCharacters_EscapesThem()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Detach(Error(new Amqp1Symbol("amqp:not-found"), "no\u001b\nq"))]);

        var failure = await RunAsync(connection, new MemoryStream());

        Assert.AreEqual("AMQP 1.0 detach error: amqp:not-found: no\\x1B\\x0Aq", failure!.Message);
    }

    [TestMethod]
    public async Task RunAsync_DetachWithErrorAfterAttach_EndsWithTheConditionsExitCode_Part2Section2_6_3()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Detach(Error(new Amqp1Symbol("amqp:not-found"), "no queue q"))]);

        var failure = await RunAsync(connection, new MemoryStream());

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, failure!.ExitCode);
        Assert.AreEqual("AMQP 1.0 detach error: amqp:not-found: no queue q", failure.Message);
    }

    [TestMethod]
    public async Task RunAsync_ClosingDetachWithErrorAfterAttach_AnswersWithAClosingDetachAndReportsTheError_Part2Section2_6_5()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Detach(Error(new Amqp1Symbol("amqp:unauthorized-access"), "no"))]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi");

        Assert.AreEqual("AMQP 1.0 detach error: amqp:unauthorized-access: no", failure!.Message);
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,detach", Names(connection));
        Assert.IsTrue(true.Equals(Written(connection)[^1].Performative!["closed"]));
        Assert.IsNull(Written(connection)[^1].Performative!["error"]);
    }

    [TestMethod]
    public async Task RunAsync_ClosingDetachWithoutErrorAfterAttach_AnswersWithAClosingDetachAndEndsWithWeirdServerReply_Part2Section2_6_5()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Detach()]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,detach", Names(connection));
    }

    [TestMethod]
    public async Task RunAsync_CloseWithErrorAfterAttach_AnswersWithCloseAndReportsTheError_Part2Section2_4_3()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(true), .. Close(Error(new Amqp1Symbol("amqp:internal-error"), "bye"))]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("AMQP 1.0 close error: amqp:internal-error: bye", failure.Message);
        Assert.AreEqual("header,sasl-init,header,open,begin,attach,close", Names(connection));
        Assert.IsNull(Written(connection)[^1].Performative!["error"]);
    }

    [TestMethod]
    public async Task RunAsync_UnexpectedPerformative_EndsWithWeirdServerReply()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Open(), .. End()]);

        var failure = await RunAsync(connection, new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        Assert.AreEqual("Weird server reply: AMQP 1.0 end where begin was expected", failure.Message);
    }

    [TestMethod]
    public async Task RunAsync_MalformedReply_EndsWithWeirdServerReply()
    {
        ScriptedAmqp1Connection connection = new([.. SaslHeader, .. Mechanisms("ANONYMOUS"), .. Outcome(0), .. Amqp1ProtocolHeader.Write(Amqp1ProtocolHeader.TlsProtocolId)]);

        var failure = await RunAsync(connection, new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure!.ExitCode);
        StringAssert.StartsWith(failure.Message, "Weird server reply: malformed AMQP 1.0 reply: ");
    }

    [TestMethod]
    public async Task RunAsync_OutputFails_EndsWithWriteError()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("abc"), settled: true)]);

        var failure = await RunAsync(connection, new FailingStream());

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 3 returned 0", failure.Message);
    }

    [TestMethod]
    public async Task RunAsync_OutputFails_SettlesTheDeliveryReleasedSoTheMessageIsNotConsumed_Ext204()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("abc"))]);

        var failure = await RunAsync(connection, new FailingStream());

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        var disposition = Written(connection).Single(frame => frame.Performative?.Type == Amqp1CompositeType.Disposition).Performative!;
        Assert.IsTrue((bool)disposition["settled"]!);
        Assert.AreEqual(Amqp1CompositeType.Released, Amqp1Composite.Read(disposition["state"]).Type);
    }

    [TestMethod]
    public async Task RunAsync_OutputFailsAtFlush_SettlesTheDeliveryReleasedSoTheMessageIsNotConsumed_Ext217()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("abc"))]);

        var failure = await RunAsync(connection, new UnflushableStream());

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        var disposition = Written(connection).Single(frame => frame.Performative?.Type == Amqp1CompositeType.Disposition).Performative!;
        Assert.AreEqual(Amqp1CompositeType.Released, Amqp1Composite.Read(disposition["state"]).Type);
    }

    [TestMethod]
    [DataRow("map", "a map")]
    [DataRow("list", "a list")]
    [DataRow("array", "an array")]
    [DataRow("described", "a described value")]
    [DataRow("decimal", "a decimal")]
    public async Task RunAsync_NoBodyValueWithNoTextForm_WritesNothingReleasesItAndFailsWithExit23_Ext261(string kind, string named)
    {
        object value = kind switch
        {
            "map" => new Amqp1Map([new("k1", "val1")]),
            "list" => new List<object?> { 1 },
            "array" => new Amqp1Array(Amqp1FormatCode.SmallInt, [1]),
            "described" => new Amqp1Described(new Amqp1Symbol("d"), "v"),
            _ => new Amqp1Decimal(new byte[4]),
        };
        var message = Message(new Amqp1Section(Amqp1SectionType.AmqpValue, value));
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(message)]);

        var failure = await RunAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        Assert.AreEqual($"AMQP 1.0 message body holds {named}, which cannot be written; the message was not accepted", failure.Message);
        Assert.AreEqual(0, output.Length);
        var disposition = Written(connection).Single(frame => frame.Performative?.Type == Amqp1CompositeType.Disposition).Performative!;
        Assert.AreEqual(Amqp1CompositeType.Released, Amqp1Composite.Read(disposition["state"]).Type);
    }

    [TestMethod]
    public async Task RunAsync_NoBodySequenceHoldingAMap_WritesNoneOfIt_Ext261()
    {
        var message = Message(new Amqp1Section(Amqp1SectionType.AmqpSequence, new List<object?> { "a", new Amqp1Map([]) }));
        MemoryStream output = new();
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(message)]);

        var failure = await RunAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public void OutputBytesOf_EachValueKind_WritesItsText()
    {
        Assert.AreEqual("ab", Text(new byte[] { (byte)'a', (byte)'b' }));
        Assert.AreEqual("s", Text("s"));
        Assert.AreEqual("sym", Text(new Amqp1Symbol("sym")));
        Assert.AreEqual("true", Text(true));
        Assert.AreEqual("false", Text(false));
        Assert.AreEqual("1.5", Text(1.5));
        Assert.AreEqual("", Text(null));
        Assert.AreEqual("-5", Text(new Amqp1Timestamp(-5)));
        Assert.IsNull(Amqp1ClientFlow.OutputBytesOf(new List<object?> { 1 }));
    }

    private static string Text(object? value) => Encoding.UTF8.GetString(Amqp1ClientFlow.OutputBytesOf(value)!);

    [TestMethod]
    public async Task RunAsync_PeerIdleTimeOut1000ms_SendsAnEmptyFrameEvery500msWhileWaitingForTheOutcome_Part2Section2_4_5()
    {
        ManualAmqp1TimeProvider clock = new();
        ScriptedAmqp1Connection connection = new(
            [.. Authenticated, .. Open(idleTimeOut: 1000), .. Begin, .. Attach(true), .. Flow(1)],
            [.. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed])
        { HoldsRead = 1 };

        Task<Amqp1ClientException?> run = RunAsync(connection, new MemoryStream(), "hi", clock);
        await connection.ReadHeld;
        await clock.TimerCreated.WaitAsync();
        clock.Advance(TimeSpan.FromMilliseconds(499));
        int beforeHalf = Heartbeats(connection);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        await clock.TimerCreated.WaitAsync();
        clock.Advance(TimeSpan.FromMilliseconds(500));
        await clock.TimerCreated.WaitAsync();
        connection.ReleaseHeldRead();
        var failure = await run;

        Assert.IsNull(failure);
        Assert.AreEqual(0, beforeHalf);
        Assert.AreEqual(2, Heartbeats(connection));
        int transfer = connection.Writes.FindIndex(write => write.Length > Heartbeat.Length && Amqp1FrameCodec.TryRead(write, out var frame, out _) && frame!.ReadBody().Performative?.Type == Amqp1CompositeType.Transfer);
        Assert.AreEqual(2, connection.Writes.Skip(transfer).Count(write => write.AsSpan().SequenceEqual(Heartbeat)));
    }

    [TestMethod]
    public async Task RunAsync_PeerIdleTimeOutZero_SendsNoEmptyFrames_Part2Section2_4_5()
    {
        ManualAmqp1TimeProvider clock = new();
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Open(idleTimeOut: 0), .. Begin, .. Attach(true), .. Flow(1),
            .. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed]);

        var failure = await RunAsync(connection, new MemoryStream(), "hi", clock);

        Assert.IsNull(failure);
        Assert.AreEqual(0, clock.TimerCreated.CurrentCount);
        Assert.AreEqual(0, Heartbeats(connection));
    }

    [TestMethod]
    public async Task RunAsync_HeartbeatWriteFailsWhileWaitingForTheLastReply_TransferStillSucceeds_Part2Section2_4_5()
    {
        ManualAmqp1TimeProvider clock = new();
        ScriptedAmqp1Connection scripted = new(
            [.. Authenticated, .. Open(idleTimeOut: 1000), .. Begin, .. Attach(true), .. Flow(1)],
            [.. Disposition(State(Amqp1CompositeType.Accepted))], Detach(), End(), Close())
        { HoldsRead = 4 };
        HeartbeatRejectingConnection connection = new(scripted);

        Task<Amqp1ClientException?> run = RunAsync(connection, new MemoryStream(), "hi", clock);
        await scripted.ReadHeld;
        await clock.TimerCreated.WaitAsync();
        clock.Advance(TimeSpan.FromMilliseconds(500));
        await connection.HeartbeatRejected;
        scripted.ReleaseHeldRead();
        var failure = await run;

        Assert.IsNull(failure);
    }

    [TestMethod]
    public async Task RunAsync_HeartbeatWriteFailsAndBrokerEndsWithError_ReportsTheBrokersExitCode_Part2Section2_4_5()
    {
        ManualAmqp1TimeProvider clock = new();
        ScriptedAmqp1Connection scripted = new(
            [.. Authenticated, .. Open(idleTimeOut: 1000), .. Begin, .. Attach(true), .. Flow(1)],
            End(Error(new Amqp1Symbol("amqp:not-found"), "no queue q")))
        { HoldsRead = 1 };
        HeartbeatRejectingConnection connection = new(scripted);

        Task<Amqp1ClientException?> run = RunAsync(connection, new MemoryStream(), "hi", clock);
        await scripted.ReadHeld;
        await clock.TimerCreated.WaitAsync();
        clock.Advance(TimeSpan.FromMilliseconds(500));
        await connection.HeartbeatRejected;
        scripted.ReleaseHeldRead();
        var failure = await run;

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, failure!.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_HeartbeatWriteFailsAndTheExchangeIsCancelledByIt_ReportsTheSendFailure_Part2Section2_4_5()
    {
        ManualAmqp1TimeProvider clock = new();
        ScriptedAmqp1Connection scripted = new(
            [.. Authenticated, .. Open(idleTimeOut: 1000), .. Begin, .. Attach(true), .. Flow(1)],
            [.. Disposition(State(Amqp1CompositeType.Accepted)), .. Closed])
        { HoldsRead = 1 };
        HeartbeatRejectingConnection connection = new(scripted);

        Task<Amqp1ClientException?> run = RunAsync(connection, new MemoryStream(), "hi", clock);
        await scripted.ReadHeld;
        await clock.TimerCreated.WaitAsync();
        clock.Advance(TimeSpan.FromMilliseconds(500));
        await connection.ReadCancelled;
        scripted.ReleaseHeldRead();
        var failure = await run;

        Assert.AreEqual(CurlExitCode.SendError, failure!.ExitCode);
    }

    private sealed class HeartbeatRejectingConnection(ScriptedAmqp1Connection inner) : IConnection
    {
        private readonly TaskCompletionSource rejected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task HeartbeatRejected => rejected.Task;

        private readonly TaskCompletionSource readCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Completes once the token of a read has been cancelled.</summary>
        public Task ReadCancelled => readCancelled.Task;

        public bool IsSecure => inner.IsSecure;

        public System.Net.EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            cancellationToken.Register(() => readCancelled.TrySetResult());
            return inner.ReadAsync(buffer, cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (buffer.Span.SequenceEqual(Heartbeat))
            {
                rejected.TrySetResult();
                throw new IOException("reset");
            }

            return inner.WriteAsync(buffer, cancellationToken);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    [TestMethod]
    public async Task RunAsync_OutputLosesTheBodyWithoutFailingTheWrite_SettlesTheDeliveryReleased_Ext217()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("abc"))]);

        var failure = await RunAsync(connection, new BufferingLosingStream());

        Assert.AreEqual(CurlExitCode.WriteError, failure!.ExitCode);
        var disposition = Written(connection).Single(frame => frame.Performative?.Type == Amqp1CompositeType.Disposition).Performative!;
        Assert.AreEqual(Amqp1CompositeType.Released, Amqp1Composite.Read(disposition["state"]).Type);
    }

    /// <summary>A buffered output that loses its bytes: writes and ordinary flushes succeed, only a confirming flush fails.</summary>
    private sealed class BufferingLosingStream : MemoryStream
    {
        public override Task FlushAsync(CancellationToken cancellationToken) =>
            OutputDeliveryConfirmation.IsRequested ? Task.FromException(new IOException("lost")) : Task.CompletedTask;
    }

    private static int Heartbeats(ScriptedAmqp1Connection connection) =>
        connection.Writes.ToArray().Count(write => write.AsSpan().SequenceEqual(Heartbeat));

    private static async Task<Amqp1ClientException?> RunAsync(IConnection connection, Stream output, string? body = null, TimeProvider? clock = null)
    {
        try
        {
            await new Amqp1ClientFlow(connection, output, NoTransferProgress.Instance, clock ?? TimeProvider.System, CancellationToken.None)
                .RunAsync(null, "broker", "c", "q", body is null ? (ReadOnlyMemory<byte>?)null : Encoding.UTF8.GetBytes(body));
            return null;
        }
        catch (Amqp1ClientException failure)
        {
            return failure;
        }
    }

    private sealed class FailingStream : MemoryStream
    {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new IOException("full");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("full");
    }

    private sealed class UnflushableStream : MemoryStream
    {
        public override Task FlushAsync(CancellationToken cancellationToken) => throw new IOException("pipe closed");
    }

    [TestMethod]
    public async Task RunAsync_AcceptedMessage_IsDeclaredUnrepeatableSoRetryKeepsIt_Ext235()
    {
        ScriptedAmqp1Connection connection = new([.. Authenticated, .. Opened(false), .. Transfer(DataMessage("abc")), .. Closed]);
        DeclaredOutputStream output = new();

        Assert.IsNull(await RunAsync(connection, output));

        Assert.AreEqual("abc", output.Declared);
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
}

using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Api.Options.Protocols;
using Curl.WebSocket;

namespace Curl.Engine;

/// <summary>
/// A connect-only <c>curl_ws_send</c> on a connection that takes only some bytes without waiting, as curl 8.24.0's
/// <c>lib/ws.c</c> answers it (<c>ws_enc_send</c>, <c>ws_flush</c>, <c>ws_enc_add_pending</c>; upstream lib2313,
/// BL-6867, ADR-1653).
/// </summary>
[TestClass]
public sealed class ManagedEasyWebSocketSendBufferTests
{
    private static readonly byte[] Twenty = "abcdefghijklmnopqrst"u8.ToArray();

    private WebSocketOptionBits options = WebSocketOptionBits.None;

    private async Task<(ManagedEasyWebSocket WebSocket, LimitedWriteConnection Peer)> OpenAsync(int room)
    {
        ManagedEasyWebSocket webSocket = new(() => true, () => options, new ManagedEasyWebSocketTests.ZeroMaskSource());
        LimitedWriteConnection peer = new() { Room = room };
        await webSocket.OpenAsync(peer, ReadOnlyMemory<byte>.Empty);
        return (webSocket, peer);
    }

    private static byte[] Frame(WsOpcode opcode, string payload) => ManagedEasyWebSocketTests.ClientFrame(opcode, true, payload);

    private static byte[] Binary(int length) =>
        WsFrameEncoder.Encode(WsOpcode.Binary, true, new byte[length], new ManagedEasyWebSocketTests.ZeroMaskSource());

    private static ValueTask<CurlWebSocketSendResult> SendAsync(ManagedEasyWebSocket webSocket, ReadOnlyMemory<byte> payload, CurlWebSocketFlags flags = CurlWebSocketFlags.Binary, long fragmentSize = 0) =>
        webSocket.SendAsync(payload, fragmentSize, flags, CancellationToken.None);

    private static ValueTask<CurlWebSocketReceiveResult> ReceiveAsync(ManagedEasyWebSocket webSocket) =>
        webSocket.ReceiveAsync(new byte[16], CancellationToken.None);

    private static byte[] Ping(string payload) => ManagedEasyWebSocketTests.ServerFrame(WsOpcode.Ping, true, payload);

    private static byte[] ServerText(string payload) => ManagedEasyWebSocketTests.ServerFrame(WsOpcode.Text, true, payload);

    [TestMethod]
    public async Task SendAsync_ConnectionTakesPartOfTheFrame_AnswersOkWithThePayloadBytesWrittenAndTheRestFinishesIt()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 10);

        CurlWebSocketSendResult first = await SendAsync(webSocket, Twenty);
        peer.Room = 100;
        CurlWebSocketSendResult rest = await SendAsync(webSocket, Twenty.AsMemory(4));

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 4), first);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 16), rest);
        CollectionAssert.AreEqual(Frame(WsOpcode.Binary, "abcdefghijklmnopqrst"), peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_ConnectionTakesNoPayloadByte_AnswersAgainAndTheSameCallLaterSendsTheFrameOnce()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 3);

        CurlWebSocketSendResult blocked = await SendAsync(webSocket, Twenty);
        peer.Room = 100;
        CurlWebSocketSendResult retried = await SendAsync(webSocket, Twenty);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), blocked);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 20), retried);
        CollectionAssert.AreEqual(Frame(WsOpcode.Binary, "abcdefghijklmnopqrst"), peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_FewerBytesThanAlreadyBuffered_AnswersBadFunctionArgument()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 10);
        await SendAsync(webSocket, Twenty);

        CurlWebSocketSendResult shorter = await SendAsync(webSocket, Twenty.AsMemory(5));

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.BadFunctionArgument, 0), shorter);
        Assert.HasCount(10, peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_EmptyFrameNotAllWritten_AnswersAgainUntilItIs()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 2);

        CurlWebSocketSendResult blocked = await SendAsync(webSocket, ReadOnlyMemory<byte>.Empty);
        peer.Room = 100;
        CurlWebSocketSendResult retried = await SendAsync(webSocket, ReadOnlyMemory<byte>.Empty);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), blocked);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 0), retried);
        CollectionAssert.AreEqual(Frame(WsOpcode.Binary, string.Empty), peer.Written);
    }

    [TestMethod]
    public async Task ReceiveAsync_PingWhileAFrameIsPartlySent_ThePongFollowsTheFramesLastByteAndPrecedesTheNextFrame()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 10);
        await SendAsync(webSocket, Twenty);
        peer.Enqueue([.. Ping("ping"), .. ServerText("x")]);

        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);
        int writtenAfterReceive = peer.Written.Length;
        peer.Room = 1000;
        CurlWebSocketSendResult rest = await SendAsync(webSocket, Twenty.AsMemory(4));
        CurlWebSocketSendResult next = await SendAsync(webSocket, "n"u8.ToArray(), CurlWebSocketFlags.Text);

        Assert.AreEqual(CurlCode.Ok, received.Result);
        Assert.AreEqual(1, received.BytesReceived);
        Assert.AreEqual(10, writtenAfterReceive);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 16), rest);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 1), next);
        CollectionAssert.AreEqual(
            (byte[])[.. Frame(WsOpcode.Binary, "abcdefghijklmnopqrst"), .. Frame(WsOpcode.Pong, "ping"), .. Frame(WsOpcode.Text, "n")],
            peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_NewFrameWhileAPongIsStillBuffered_AnswersAgainUntilThePongIsWritten()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 10);
        await SendAsync(webSocket, Twenty);
        peer.Enqueue([.. Ping("ping"), .. ServerText("x")]);
        await ReceiveAsync(webSocket);
        peer.Room = 16;

        CurlWebSocketSendResult rest = await SendAsync(webSocket, Twenty.AsMemory(4));
        CurlWebSocketSendResult blocked = await SendAsync(webSocket, "n"u8.ToArray(), CurlWebSocketFlags.Text);
        peer.Room = 100;
        CurlWebSocketSendResult next = await SendAsync(webSocket, "n"u8.ToArray(), CurlWebSocketFlags.Text);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 16), rest);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), blocked);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 1), next);
        CollectionAssert.AreEqual(
            (byte[])[.. Frame(WsOpcode.Binary, "abcdefghijklmnopqrst"), .. Frame(WsOpcode.Pong, "ping"), .. Frame(WsOpcode.Text, "n")],
            peer.Written);
    }

    [TestMethod]
    public async Task ReceiveAsync_PingWhileAnOffsetFrameHasPayloadLeft_ThePongWaitsForItsLastPart()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 1000);
        await SendAsync(webSocket, "abcd"u8.ToArray(), CurlWebSocketFlags.Text | CurlWebSocketFlags.Offset, 10);
        peer.Enqueue(Ping("p"));

        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);
        int writtenAfterReceive = peer.Written.Length;
        CurlWebSocketSendResult middle = await SendAsync(webSocket, "ef"u8.ToArray(), CurlWebSocketFlags.Text | CurlWebSocketFlags.Offset);
        int writtenAfterMiddle = peer.Written.Length;
        CurlWebSocketSendResult last = await SendAsync(webSocket, "ghij"u8.ToArray(), CurlWebSocketFlags.Text | CurlWebSocketFlags.Offset);

        Assert.AreEqual(CurlCode.Again, received.Result);
        Assert.AreEqual(10, writtenAfterReceive);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 2), middle);
        Assert.AreEqual(12, writtenAfterMiddle);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 4), last);
        CollectionAssert.AreEqual((byte[])[.. Frame(WsOpcode.Text, "abcdefghij"), .. Frame(WsOpcode.Pong, "p")], peer.Written);
    }

    [TestMethod]
    public async Task ReceiveAsync_StandalonePing_WritesThePongBeforeAnsweringAgain()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 1000);
        string payload = new('z', 125);
        peer.Enqueue([0x89, 125, .. System.Text.Encoding.ASCII.GetBytes(payload)]);

        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);

        Assert.AreEqual(new CurlWebSocketReceiveResult(CurlCode.Again, 0, default), received);
        CollectionAssert.AreEqual(WsFrameEncoder.Encode(WsOpcode.Pong, true, System.Text.Encoding.ASCII.GetBytes(payload), new ManagedEasyWebSocketTests.ZeroMaskSource()), peer.Written);
    }

    [TestMethod]
    public async Task ReceiveAsync_PongPartlyWritten_TheNextReceiveWritesItsRestWithNoNewInput()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 3);
        peer.Enqueue(Ping("ping"));

        CurlWebSocketReceiveResult first = await ReceiveAsync(webSocket);
        int writtenAfterFirst = peer.Written.Length;
        peer.Room = 100;
        CurlWebSocketReceiveResult second = await ReceiveAsync(webSocket);

        Assert.AreEqual(CurlCode.Again, first.Result);
        Assert.AreEqual(3, writtenAfterFirst);
        Assert.AreEqual(CurlCode.Again, second.Result);
        CollectionAssert.AreEqual(Frame(WsOpcode.Pong, "ping"), peer.Written);
    }

    [TestMethod]
    public async Task ReceiveAsync_PongWriteFailsWithNothingToHandOver_AnswersSendError()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 100);
        peer.WriteFailure = new IOException("peer stopped reading");
        peer.Enqueue(Ping(string.Empty));

        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);

        Assert.AreEqual(new CurlWebSocketReceiveResult(CurlCode.SendError, 0, default), received);
    }

    [TestMethod]
    public async Task ReceiveAsync_PongWriteFailsAfterAFrameWasHandedOver_HandsTheFrameOver()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 100);
        peer.WriteFailure = new IOException("peer stopped reading");
        peer.Enqueue([.. Ping(string.Empty), .. ServerText("x")]);

        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);

        Assert.AreEqual(CurlCode.Ok, received.Result);
        Assert.AreEqual(1, received.BytesReceived);
    }

    [TestMethod]
    public async Task SendAsync_EmptyFrameFinishedByAReceive_TheRetryAnswersOkAndWritesNothingMore()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 3);
        CurlWebSocketSendResult blocked = await SendAsync(webSocket, ReadOnlyMemory<byte>.Empty);
        peer.Enqueue([.. Ping("ping"), .. ServerText("x")]);
        peer.Room = 100;

        await ReceiveAsync(webSocket);
        CurlWebSocketSendResult retried = await SendAsync(webSocket, ReadOnlyMemory<byte>.Empty);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), blocked);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 0), retried);
        CollectionAssert.AreEqual((byte[])[.. Frame(WsOpcode.Binary, string.Empty), .. Frame(WsOpcode.Pong, "ping")], peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_FrameFinishedByAReceive_TheRetryAnswersOkWithTheRestAndWritesNothingMore()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 10);
        await SendAsync(webSocket, Twenty);
        peer.Enqueue([.. Ping("ping"), .. ServerText("x")]);
        peer.Room = 100;

        await ReceiveAsync(webSocket);
        int writtenAfterReceive = peer.Written.Length;
        CurlWebSocketSendResult rest = await SendAsync(webSocket, Twenty.AsMemory(4));

        Assert.AreEqual(26 + 10, writtenAfterReceive);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 16), rest);
        CollectionAssert.AreEqual((byte[])[.. Frame(WsOpcode.Binary, "abcdefghijklmnopqrst"), .. Frame(WsOpcode.Pong, "ping")], peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_PartWhileTheBufferIsFull_EncodesItOnlyOnceTheBufferDrains()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 100);
        byte[] payload = new byte[200000];

        CurlWebSocketSendResult first = await SendAsync(webSocket, payload.AsMemory(0, 140000), CurlWebSocketFlags.Binary | CurlWebSocketFlags.Offset, payload.Length);
        peer.Room = 0;
        CurlWebSocketSendResult blocked = await SendAsync(webSocket, payload.AsMemory(first.BytesSent), CurlWebSocketFlags.Binary | CurlWebSocketFlags.Offset);
        peer.Room = int.MaxValue;
        CurlWebSocketSendResult rest = await SendAsync(webSocket, payload.AsMemory(first.BytesSent), CurlWebSocketFlags.Binary | CurlWebSocketFlags.Offset);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 100 - 14), first);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), blocked);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, payload.Length - first.BytesSent), rest);
        CollectionAssert.AreEqual(Binary(payload.Length), peer.Written);
    }

    [TestMethod]
    public async Task StartFrameAsync_PongOwedWhileTheBufferIsFull_BuffersThePongBehindTheNewHead()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 0);
        await SendAsync(webSocket, new byte[140000]);
        peer.Enqueue([.. Ping("p"), .. ServerText("x")]);
        await ReceiveAsync(webSocket);

        CurlCode started = await webSocket.StartFrameAsync(CurlWebSocketFlags.Text, 0, CancellationToken.None);
        peer.Room = int.MaxValue;
        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);

        Assert.AreEqual(CurlCode.Ok, started);
        Assert.AreEqual(CurlCode.Again, received.Result);
        CollectionAssert.AreEqual((byte[])[.. Binary(140000), .. Frame(WsOpcode.Text, string.Empty), .. Frame(WsOpcode.Pong, "p")], peer.Written);
    }

    [TestMethod]
    public async Task StartFrameAsync_ConnectionTakesNothing_AnswersOkAndTheHeadGoesOutWithThePayload()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 0);

        CurlCode started = await webSocket.StartFrameAsync(CurlWebSocketFlags.Text, 2, CancellationToken.None);
        peer.Room = 100;
        CurlWebSocketSendResult sent = await SendAsync(webSocket, "hi"u8.ToArray(), CurlWebSocketFlags.None);

        Assert.AreEqual(CurlCode.Ok, started);
        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 2), sent);
        CollectionAssert.AreEqual(Frame(WsOpcode.Text, "hi"), peer.Written);
    }

    [TestMethod]
    [DataRow(5, CurlCode.Ok, 5)]
    [DataRow(0, CurlCode.Again, 0)]
    public async Task SendAsync_RawModeOnAConnectionWithLittleRoom_AnswersTheBytesItTook(int room, CurlCode expectedCode, int expectedSent)
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room);
        options = WebSocketOptionBits.RawMode;

        CurlWebSocketSendResult result = await SendAsync(webSocket, Twenty, CurlWebSocketFlags.None);

        Assert.AreEqual(new CurlWebSocketSendResult(expectedCode, expectedSent), result);
        CollectionAssert.AreEqual(Twenty[..expectedSent], peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_RawModeNothingToSend_AnswersOkWithNoByte()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 0);
        options = WebSocketOptionBits.RawMode;

        CurlWebSocketSendResult result = await SendAsync(webSocket, ReadOnlyMemory<byte>.Empty, CurlWebSocketFlags.None);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Ok, 0), result);
        Assert.IsEmpty(peer.Written);
    }

    [TestMethod]
    public async Task SendAsync_RawModeWhileAFrameIsStillBuffered_AnswersAgainAndWritesNoRawByte()
    {
        (ManagedEasyWebSocket webSocket, LimitedWriteConnection peer) = await OpenAsync(room: 3);
        await SendAsync(webSocket, Twenty);
        options = WebSocketOptionBits.RawMode;

        CurlWebSocketSendResult result = await SendAsync(webSocket, "raw"u8.ToArray(), CurlWebSocketFlags.None);

        Assert.AreEqual(new CurlWebSocketSendResult(CurlCode.Again, 0), result);
        Assert.HasCount(3, peer.Written);
    }

    [TestMethod]
    public async Task OpenAsync_PingWithTheUpgradeAndALimitedConnection_WritesWhatFitsOfThePong()
    {
        ManagedEasyWebSocket webSocket = new(() => true, () => WebSocketOptionBits.None, new ManagedEasyWebSocketTests.ZeroMaskSource());
        LimitedWriteConnection peer = new() { Room = 2 };

        await webSocket.OpenAsync(peer, Ping("ab"));
        peer.Room = 100;
        CurlWebSocketReceiveResult received = await ReceiveAsync(webSocket);

        Assert.AreEqual(CurlCode.Again, received.Result);
        CollectionAssert.AreEqual(Frame(WsOpcode.Pong, "ab"), peer.Written);
    }
}

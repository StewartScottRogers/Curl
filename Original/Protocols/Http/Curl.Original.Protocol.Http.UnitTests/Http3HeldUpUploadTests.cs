using System.Text;
using Curl.Http2;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7382: while flow control holds an HTTP/3 upload up, what the server sends is still read, so an error status, a
/// reset without STOP_SENDING or the loss of the connection ends the upload and the response is delivered, and a 1xx head is
/// written when it arrives. curl 8.24.0 delivers the same, but waits for <c>-m</c> after a reset or an answer that has ended.
/// </summary>
[TestClass]
public sealed class Http3HeldUpUploadTests
{
    private const long RequestCancelled = 0x10c;

    private const int BodyLength = 200_000;

    private const string StopSending = "* HTTP error before end of send, stop sending";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private readonly PushedBytesConnection server = new();

    private readonly FakeMultiplexedStream request;

    private readonly RecordingTransferEvents events = new();

    private readonly FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);

    private readonly ExpectedTextStream output = new();

    public Http3HeldUpUploadTests() => request = new FakeMultiplexedStream(0, []) { Incoming = server, WritesBeforeHold = 2 };

    [TestMethod]
    [DataRow(false, DisplayName = "a body of known length")]
    [DataRow(true, DisplayName = "a body of unknown length")]
    public async Task ExecuteAsync_AnErrorStatusWhileItIsHeldUp_StopsTheBodyAndDeliversTheResponse(bool ofUnknownLength)
    {
        Task<TransferResult> transfer = StartAsync(ofUnknownLength ? new StreamBody(new UnseekableStream(new byte[BodyLength]), null, "application/octet-stream") : ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        server.Push(Head("413"));
        server.Push(Data("too big\n"));
        server.Close();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("too big\n", OutputText);
        Assert.IsFalse(request.IsEndedByClient);
        Assert.AreEqual(RequestCancelled, request.AbortCode);
        CollectionAssert.Contains(events.Events, StopSending);
        CollectionAssert.Contains(events.Events, "* Connection #0 to host example.com:443 left intact");
    }

    [TestMethod]
    [DataRow("", "", CurlExitCode.Http3, DisplayName = "before any head")]
    [DataRow("100", "", CurlExitCode.Http3, DisplayName = "after a 100")]
    [DataRow("200", "", CurlExitCode.Http3, DisplayName = "after a 200's head")]
    [DataRow("200", "part", CurlExitCode.PartialFile, DisplayName = "part way through a 200's body")]
    public async Task ExecuteAsync_TheServerResetsTheStreamWhileItIsHeldUp_FailsAsWithoutAnUpload(string status, string body, CurlExitCode expected)
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        PushResponse(status, body);
        server.Fail(new MultiplexedStreamResetException((long)Http3ErrorCode.InternalError, "reset"));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(HttpTransferMessages.Http3StreamReset(0, (long)Http3ErrorCode.InternalError), result.ErrorMessage);
        Assert.AreEqual(body, OutputText);
        CollectionAssert.DoesNotContain(events.Events, StopSending);
    }

    [TestMethod]
    public async Task ExecuteAsync_ACleanResetAfterA200WhileItIsHeldUp_EndsTheTransfer()
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        PushResponse("200", "fin\n");
        server.Fail(new MultiplexedStreamResetException((long)Http3ErrorCode.NoError, "reset"));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("fin\n", OutputText);
        Assert.AreEqual(RequestCancelled, request.AbortCode);
    }

    [TestMethod]
    [DataRow("", DisplayName = "before any head")]
    [DataRow("200", DisplayName = "during a 200's body")]
    public async Task ExecuteAsync_AWriteFindsTheConnectionLost_FailsWithWhatTheReadSaysAfterWhatArrived(string status)
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes(), stream: LostAtTheSecondWrite());

        PushResponse(status, "fin\n");
        server.Fail(new MultiplexedConnectionFailedException(CurlExitCode.RecvError, "the read's words"));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("the read's words", result.ErrorMessage);
        Assert.AreEqual(status.Length == 0 ? string.Empty : "fin\n", OutputText);
    }

    [TestMethod]
    [DataRow("", DisplayName = "before any head")]
    [DataRow("200", DisplayName = "part way through a 200's body")]
    public async Task ExecuteAsync_TheServerClosesTheConnectionWhileItIsHeldUp_WritesTheFailureAsAVerboseLineOnce(string status)
    {
        const string Draining = "ngtcp2_conn_writev_stream returned error: ERR_DRAINING";
        Task<TransferResult> transfer = StartAsync(ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        PushResponse(status, "part");
        server.Fail(new MultiplexedConnectionFailedException(CurlExitCode.RecvError, Draining));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Draining, result.ErrorMessage);
        Assert.AreEqual(1, events.Events.Count(line => line == "* " + Draining));
    }

    // curl 8.24.0 is still waiting after the whole 413 when the close reaches it, at any delay, and exits 56; without a close it
    // waits for -m, so its 56 is that hang and is not copied (BL-7434, Known-Upstream-Curl-Defects.md).
    [TestMethod]
    [DataRow("200", DisplayName = "a 200")]
    [DataRow("413", DisplayName = "a 413, which stopped the upload")]
    public async Task ExecuteAsync_AWriteFindsTheConnectionLostBehindAResponseThatEnded_DeliversIt(string status)
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes(), stream: LostAtTheSecondWrite());

        PushResponse(status, "one ");
        server.Push(Data("two\n"));
        server.Close();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("one two\n", OutputText);
    }

    [TestMethod]
    public async Task ExecuteAsync_A200WhileItIsHeldUp_SendsTheWholeBodyOnceTheServerTakesItAndDeliversEveryPiece()
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        PushResponse("200", "one ");
        server.Push(Data("two "));
        server.Push(Data("three\n"));
        await server.DrainedAsync().WaitAsync(NeverArrives);
        request.ReleaseHeldWrites();
        await request.EndedByClient.WaitAsync(NeverArrives);
        server.Close();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("one two three\n", OutputText);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
        Assert.IsTrue(request.IsEndedByClient);
        Assert.IsNull(request.AbortCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_A200ThatEndsTheStreamWhileItIsHeldUp_SendsTheWholeBodyOnceTheServerTakesIt()
    {
        FakeMultiplexedStream answered = new(0, [.. Head("200"), .. Data("fin\n")]) { WritesBeforeHold = 2 };

        Task<TransferResult> transfer = StartAsync(ZeroBytes(), stream: answered);
        await answered.WriteHeld.WaitAsync(NeverArrives);
        answered.ReleaseHeldWrites();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("fin\n", OutputText);
        Assert.AreEqual((long)BodyLength, result.Report!.UploadSize);
        Assert.IsTrue(answered.IsEndedByClient);
    }

    [TestMethod]
    [DataRow("Expect:", DisplayName = "without a wait for 100 Continue")]
    [DataRow("Expect: 100-continue", DisplayName = "after the wait for 100 Continue ran out")]
    public async Task ExecuteAsync_100sArriveWhileItIsHeldUp_WritesEachAtOnce(string expect)
    {
        const string Continue = "HTTP/3 100 \r\n\r\n";
        ExpectedTextStream headers = new();

        Task<TransferResult> transfer = StartAsync(ZeroBytes(), expect, headers);
        time.Advance(HttpRequestOptions.DefaultContinueWait);
        await request.WriteHeld.WaitAsync(NeverArrives);
        server.Push(Head("100"));
        await headers.HoldsAsync(Continue).WaitAsync(NeverArrives);
        server.Push(Head("100"));
        await headers.HoldsAsync(Continue + Continue).WaitAsync(NeverArrives);
        server.Push(Head("413"));
        server.Close();
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Continue + Continue + "HTTP/3 413 \r\n\r\n", headers.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheMaximumTimePassesWhileItIsHeldUp_FailsWith28()
    {
        Task<TransferResult> transfer = StartAsync(ZeroBytes());
        await request.WriteHeld.WaitAsync(NeverArrives);
        time.Advance(MaximumTime);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(RequestCancelled, request.AbortCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheMaximumTimePassesWhileTheSourceIsRead_FailsWith28()
    {
        StreamBody body = new(new ActingSource(() => time.Advance(MaximumTime)), BodyLength, "application/octet-stream");

        TransferResult result = await StartAsync(body).WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheServerResetsTheStreamBetweenTwoPiecesAfterTheWaitRanOut_SendsNoMore()
    {
        // Completing this runs the pending read of the response inline, so the reset has been taken before the source's second read returns.
        TaskCompletionSource reset = new();
        FakeMultiplexedStream stream = new(0, []) { ReadsAfter = reset.Task, EndException = new MultiplexedStreamResetException((long)Http3ErrorCode.InternalError, "reset") };
        StreamBody body = new(new ActingSource(reset.SetResult), BodyLength, "application/octet-stream");

        Task<TransferResult> transfer = StartAsync(body, "Expect: 100-continue", stream: stream);
        time.Advance(HttpRequestOptions.DefaultContinueWait);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Http3, result.ExitCode, result.ErrorMessage);
        Assert.IsLessThan(BodyLength / 2, (int)stream.Written.Length);
    }

    [TestMethod]
    public async Task WriteAsync_FlowControlHoldsTheBodyUp_CompletesOnceItHasGoneOut()
    {
        await using Http3Session session = new(new FakeMultiplexedConnection(request));
        Http3StreamConnection stream = new(session, "https", BodyLength, false, null, HttpFrameLog.Silent, new Http3StreamTrace(events));
        await stream.WriteAsync("PUT / HTTP/3\r\nHost: example.com\r\n\r\n"u8.ToArray(), CancellationToken.None);

        Task written = stream.WriteAsync(new byte[BodyLength], CancellationToken.None).AsTask();
        await request.WriteHeld.WaitAsync(NeverArrives);
        Assert.IsFalse(written.IsCompleted);
        request.ReleaseHeldWrites();
        await written.WaitAsync(NeverArrives);

        Assert.IsTrue(request.IsEndedByClient);
        Assert.AreEqual(0L, stream.TakeBodyBytesNotSent());
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a 200 that leaves the stream open")]
    [DataRow(true, DisplayName = "a 200 that ends the stream")]
    public async Task ExecuteAsync_A200WhileItIsHeldUp_WritesItAtOnceAndTimesOutWith28(bool endsStream)
    {
        ExpectedTextStream headers = new();

        Task<TransferResult> transfer = StartAsync(ZeroBytes(), headers: headers);
        await request.WriteHeld.WaitAsync(NeverArrives);
        PushResponse("200", "fin\n");
        if (endsStream)
        {
            server.Close();
        }

        await headers.HoldsAsync("HTTP/3 200 \r\n\r\n").WaitAsync(NeverArrives);
        await output.HoldsAsync("fin\n").WaitAsync(NeverArrives);
        time.Advance(MaximumTime);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("fin\n", OutputText);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheEndingWriteFailsAfterA200ThatFollowsTheRanOutWait_DeliversItAndFailsWith55()
    {
        // Completing this runs the pending read of the response inline, so the 200 has been taken before the ending write.
        TaskCompletionSource answered = new();
        FakeMultiplexedStream stream = new(0, [.. Head("200"), .. Data("fin\n")]) { ReadsAfter = answered.Task };

        // A body of unknown length ends with a write of its own, which finds the connection gone.
        StreamBody body = new(
            new EndingSource(() =>
            {
                answered.SetResult();
                stream.WriteException = new MultiplexedConnectionFailedException(CurlExitCode.SendError, "the write's words");
            }),
            null,
            "application/octet-stream");

        Task<TransferResult> transfer = StartAsync(body, "Expect: 100-continue", stream: stream);
        time.Advance(HttpRequestOptions.DefaultContinueWait);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("fin\n", OutputText);
    }

    private FakeMultiplexedStream LostAtTheSecondWrite() => new(0, [])
    {
        Incoming = server,
        WriteException = new MultiplexedConnectionFailedException(CurlExitCode.SendError, "the write's words"),
        WritesBeforeWriteException = 2,
    };

    private static TimeSpan MaximumTime => TimeSpan.FromSeconds(20);

    private string OutputText => output.Text;

    private static BytesBody ZeroBytes() => new(new byte[BodyLength], "application/octet-stream");

    private void PushResponse(string status, string body)
    {
        if (status.Length > 0)
        {
            server.Push(Head(status));
        }

        if (status.Length > 0 && body.Length > 0)
        {
            server.Push(Data(body));
        }
    }

    private static byte[] Head(string status) =>
        new Http3HeadersFrame(new QpackEncoder(0, 0).EncodeFieldSection(0, [new HeaderField(":status", status)])).ToBytes();

    private static byte[] Data(string text) => new Http3DataFrame(Encoding.Latin1.GetBytes(text)).ToBytes();

    private Task<TransferResult> StartAsync(HttpRequestBody body, string expect = "Expect:", Stream? headers = null, FakeMultiplexedStream? stream = null)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("https://example.com/"),
            Output = output,
            HeaderOutput = headers,
            Events = events,
            TimeProvider = time,
            MaxTime = MaximumTime,
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http3Only, Headers = [expect], Body = body },
        };

        return new HttpProtocolHandler(new Http3SessionConnector(new FakeMultiplexedConnection(stream ?? request)), new SilentAuthenticator())
            .ExecuteAsync(context).AsTask();
    }

    /// <summary>A source of <see cref="BodyLength" /> zero bytes, of unknown length, that does something as it reports its end.</summary>
    private sealed class EndingSource(Action act) : MemoryStream(new byte[BodyLength])
    {
        public override bool CanSeek => false;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = Read(buffer.Span);
            if (read == 0)
            {
                act();
            }

            return ValueTask.FromResult(read);
        }
    }

    /// <summary>A source of <see cref="BodyLength" /> zero bytes whose second read does something first.</summary>
    private sealed class ActingSource(Action act) : MemoryStream(new byte[BodyLength])
    {
        private int reads;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            reads++;
            if (reads == 2)
            {
                act();
            }

            return ValueTask.FromResult(Read(buffer.Span));
        }
    }
}

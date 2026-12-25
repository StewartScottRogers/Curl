using System.Net.Sockets;
using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7362: while the peer takes no more of an HTTP/2 upload, the frames it sends are still read, so its answer, its
/// reset of the stream or its close ends the upload, as curl 8.24.0 ends it.
/// </summary>
[TestClass]
public sealed class Http2HeldUpUploadTests
{
    private static readonly byte[] TooBig = "too big\n"u8.ToArray();

    private readonly PushedBytesConnection peer = new();

    private readonly HpackEncoder server = new();

    private readonly DataHoldingConnection connection;

    private readonly Http2Session session;

    public Http2HeldUpUploadTests()
    {
        connection = new DataHoldingConnection(peer);
        session = new Http2Session(connection);
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));
    }

    [TestMethod]
    [DataRow(1000, DisplayName = "in its last piece")]
    [DataRow(200_000, DisplayName = "with more to send")]
    public async Task WriteAsync_ThePeerAnswersWhileItIsHeldUp_StopsAndGivesTheAnswer(int bodyLength)
    {
        Http2StreamConnection upload = await StartAsync(bodyLength);

        Task write = upload.WriteAsync(new byte[bodyLength], CancellationToken.None).AsTask();
        await connection.DataHeld;
        Answer(isEndStream: true);
        await write;

        Assert.AreEqual("HTTP/2 413 \r\n\r\ntoo big\n", await ReadToEndAsync(upload));
        Assert.IsTrue(session.AcceptsNewStreams, "curl 8.24.0 sends its next request on the same connection.");
    }

    [TestMethod]
    public async Task ShutDownAsync_AfterAnAnswerLeftTheUploadHeldUp_EndsAtOnce()
    {
        Http2StreamConnection upload = await StartAsync(1000);
        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        Answer(isEndStream: true);
        await write;

        Assert.IsTrue(session.ShutDownAsync(CancellationToken.None).IsCompletedSuccessfully);
    }

    [TestMethod]
    public async Task EndRequestAsync_ThePeerAnswersWhileItIsHeldUp_Ends()
    {
        Http2StreamConnection upload = await StartAsync(bodyLength: null);

        Task end = upload.EndRequestAsync(CancellationToken.None).AsTask();
        await connection.DataHeld;
        Answer(isEndStream: true);
        await end;

        Assert.AreEqual("HTTP/2 413 \r\n\r\ntoo big\n", await ReadToEndAsync(upload));
    }

    [TestMethod]
    public async Task WriteAsync_AnErrorStatusStopsTheUploadWhileItIsHeldUp_Ends()
    {
        Http2StreamConnection upload = await StartAsync(1000);
        upload.StopsUploadAtErrorStatus = true;

        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        Answer(isEndStream: false);
        await write;

        Assert.IsTrue(upload.IsUploadStopped);
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerResetsTheStreamWhileItIsHeldUp_FailsWith92()
    {
        HttpTransferException failure = await FailureOfHeldUpWriteAsync(
            () => peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError))));

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2StreamResetByServer(1, Http2ErrorCode.InternalError), failure.Message);
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerClosesWhileItIsHeldUp_FailsWith16()
    {
        HttpTransferException failure = await FailureOfHeldUpWriteAsync(peer.Close);

        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2FramingError, failure.Message);
    }

    [TestMethod]
    public async Task WriteAsync_ReadingTheConnectionFailsWhileItIsHeldUp_FailsWith56()
    {
        HttpTransferException failure = await FailureOfHeldUpWriteAsync(
            () => peer.Fail(new IOException("reset", new SocketException((int)SocketError.ConnectionReset))));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        StringAssert.StartsWith(failure.Message, "Recv failure: ");
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerSends100ThenAnswersWhileItIsHeldUp_StopsAndGivesBoth()
    {
        Http2StreamConnection upload = await StartAsync(200_000);

        Task write = upload.WriteAsync(new byte[200_000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        SendContinue();
        Answer(isEndStream: true);
        await write;

        Assert.AreEqual("HTTP/2 100 \r\n\r\nHTTP/2 413 \r\n\r\ntoo big\n", await ReadToEndAsync(upload));
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerSends100ThenResetsTheStreamWhileItIsHeldUp_FailsWith92()
    {
        HttpTransferException failure = await FailureOfHeldUpTransferAsync(() =>
        {
            SendContinue();
            peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError)));
        });

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerSends100ThenClosesWhileItIsHeldUp_FailsWith16()
    {
        HttpTransferException failure = await FailureOfHeldUpTransferAsync(() =>
        {
            SendContinue();
            peer.Close();
        });

        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
    }

    [TestMethod]
    public async Task WriteAsync_ThePeerReadsOnAfterSendingAnotherFrame_SendsTheWholeBody()
    {
        Http2StreamConnection upload = await StartAsync(1000);

        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreatePing(7, isAcknowledgement: false)));
        connection.FinishWrites();
        await write;

        Answer(isEndStream: true);
        Assert.AreEqual("HTTP/2 413 \r\n\r\ntoo big\n", await ReadToEndAsync(upload));
        Assert.AreEqual(1000, await DataLengthWrittenAsync());
    }

    [TestMethod]
    public async Task WriteAsync_TheHeldUpWriteFailsAfterThePeerAnswered_GivesTheAnswer()
    {
        Http2StreamConnection upload = await StartAsync(200_000);

        Task write = upload.WriteAsync(new byte[200_000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        connection.FailWrites(new IOException("The peer has gone."));
        Answer(isEndStream: true);
        await write;

        Assert.AreEqual("HTTP/2 413 \r\n\r\ntoo big\n", await ReadToEndAsync(upload));
    }

    [TestMethod]
    public async Task WriteAsync_TheHeldUpWriteFailsBeforeTheRead_FailsWithTheRead()
    {
        HttpTransferException failure = await FailureOfHeldUpWriteAsync(() =>
        {
            connection.FailWrites(new IOException("The peer has gone."));
            peer.Fail(new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));
        });

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "the read finds the end of the connection")]
    [DataRow(true, DisplayName = "the read fails without naming the reset, as over TLS")]
    public async Task WriteAsync_TheHeldUpWriteFindsTheResetBeforeTheRead_FailsAsAReceive(bool readFails)
    {
        HttpTransferException failure = await FailureOfHeldUpWriteAsync(() =>
        {
            connection.FailWrites(new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));
            if (readFails)
            {
                peer.Fail(new IOException("The connection ended without close_notify."));
            }
            else
            {
                peer.Close();
            }
        });

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        StringAssert.StartsWith(failure.Message, "Recv failure: ");
    }

    [TestMethod]
    public async Task WriteAsync_CancelledWhileItIsHeldUp_EndsAndTheConnectionTakesNoNewStream()
    {
        Http2StreamConnection upload = await StartAsync(1000);
        using CancellationTokenSource maximumTime = new();

        Task write = upload.WriteAsync(new byte[1000], maximumTime.Token).AsTask();
        await connection.DataHeld;
        await maximumTime.CancelAsync();

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => write);
        Assert.IsFalse(session.AcceptsNewStreams);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledAfterTheHeldUpWriteFailed_EndsAsCancelled()
    {
        Http2StreamConnection upload = await StartAsync(1000);
        using CancellationTokenSource maximumTime = new();

        Task write = upload.WriteAsync(new byte[1000], maximumTime.Token).AsTask();
        await connection.DataHeld;
        connection.FailWrites(new IOException("The peer has gone."));
        await maximumTime.CancelAsync();

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => write);
    }

    [TestMethod]
    public async Task ReadAsync_OfAnotherStreamWhileAnUploadIsHeldUp_GivesItsResponse()
    {
        Http2StreamConnection other = await StartAsync(0);
        Http2StreamConnection upload = await StartAsync(1000);

        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200")]), isEndStream: true, isEndHeaders: true)));

        Assert.AreEqual("HTTP/2 200 \r\n\r\n", await ReadToEndAsync(other));
        Assert.IsFalse(write.IsCompleted);
    }

    [TestMethod]
    public async Task WriteAsync_AnotherReadOfTheStreamTakesTheResetWhileItIsHeldUp_Ends()
    {
        Http2StreamConnection upload = await StartAsync(1000);
        Task<string> response = ReadToEndAsync(upload);

        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError)));
        await write;

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => response);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }

    private async Task<HttpTransferException> FailureOfHeldUpWriteAsync(Action peerActs)
    {
        Http2StreamConnection upload = await StartAsync(1000);
        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        peerActs();
        return await Assert.ThrowsExactlyAsync<HttpTransferException>(() => write);
    }

    // The failure of the write, or of reading the response after a write that ended without one.
    private async Task<HttpTransferException> FailureOfHeldUpTransferAsync(Action peerActs)
    {
        Http2StreamConnection upload = await StartAsync(1000);
        Task write = upload.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await connection.DataHeld;
        peerActs();
        return await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            await write;
            await ReadToEndAsync(upload);
        });
    }

    private void SendContinue() =>
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "100")]), isEndStream: false, isEndHeaders: true)));

    private async Task<Http2StreamConnection> StartAsync(long? bodyLength)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", bodyLength, ignoresBody: false);
        await stream.WriteAsync("PUT /up HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return stream;
    }

    private void Answer(bool isEndStream)
    {
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "413")]), isEndStream: false, isEndHeaders: true)));
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, TooBig, isEndStream)));
    }

    private static async Task<string> ReadToEndAsync(Http2StreamConnection stream)
    {
        StringBuilder read = new();
        byte[] buffer = new byte[256];
        int count;
        while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            read.Append(Encoding.Latin1.GetString(buffer, 0, count));
        }

        return read.ToString();
    }

    private async Task<int> DataLengthWrittenAsync()
    {
        using MemoryStream frames = new(peer.Written[Http2Connection.ClientPreface.Length..]);
        int length = 0;
        while (await Http2FrameCodec.ReadAsync(frames, Http2FrameCodec.DefaultMaximumFrameSize, CancellationToken.None) is { } frame)
        {
            length += frame.Type == Http2FrameType.Data ? frame.Payload.Length : 0;
        }

        return length;
    }
}

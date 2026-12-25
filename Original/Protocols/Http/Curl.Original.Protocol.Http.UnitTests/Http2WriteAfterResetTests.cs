using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7065 and BL-7155: a write that follows an RST_STREAM or a connection error another stream's read came across ends as the transfer's
/// result, not as an unhandled <see cref="InvalidOperationException" />. Pins BL-7236: on a connection a frame failed, the transfer that
/// read it, the transfer the frame names and every other one get the messages curl 8.24.0 gives them.
/// </summary>
[TestClass]
public sealed class Http2WriteAfterResetTests
{
    [TestMethod]
    public async Task WriteAsync_AfterAnotherStreamReadTheReset_FailsTheTransferWith92()
    {
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: 6, Reset(Http2ErrorCode.Cancel));
        await upload.WriteAsync("abc"u8.ToArray(), CancellationToken.None);
        await ReadToEndAsync(other);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            await upload.WriteAsync("def"u8.ToArray(), CancellationToken.None);
            _ = await ReadToEndAsync(upload);
        });

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2StreamResetByServer(1, Http2ErrorCode.Cancel), failure.Message);
    }

    [TestMethod]
    public async Task EndRequestAsync_AfterAnotherStreamReadTheReset_FailsTheNextReadWith92()
    {
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: null, Reset(Http2ErrorCode.InternalError));
        await ReadToEndAsync(other);

        await upload.EndRequestAsync(CancellationToken.None);
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(upload));

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }

    [TestMethod]
    public async Task WriteAsync_AfterAWholeResponseAndACleanReset_KeepsTheResponse()
    {
        HpackEncoder server = new();
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(
            bodyLength: 3,
            server,
            Head(server, 1),
            Reset(Http2ErrorCode.NoError));
        await ReadToEndAsync(other);

        await upload.WriteAsync("abc"u8.ToArray(), CancellationToken.None);

        Assert.AreEqual("HTTP/2 200 \r\n\r\n", await ReadToEndAsync(upload));
    }

    // One bad frame ended a whole -Z run with exit 2 when an upload wrote after another stream had read it (BL-7155).
    // curl 8.24.0 gives the shutting down to the first transfer and the framing layer to the others (BL-7236).
    [TestMethod]
    public async Task WriteAsync_OnTheFirstStreamAfterAnotherReadAFrameThatFailedTheConnection_FailsWithTheShutDown()
    {
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: 3, DataOnStreamZero);
        HttpTransferException read = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(other));

        HttpTransferException written = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            () => upload.WriteAsync("abc"u8.ToArray(), CancellationToken.None).AsTask());

        Assert.AreEqual(HttpTransferMessages.Http2FramingError, read.Message);
        Assert.AreEqual(CurlExitCode.Http2, written.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError), written.Message);
    }

    [TestMethod]
    public async Task ReadAsync_OnTheFirstStreamThatReadTheFrame_FailsWithTheShutDownAndTheOtherWithTheFramingError()
    {
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: null, DataOnStreamZero);

        HttpTransferException first = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(upload));
        HttpTransferException second = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(other));

        Assert.AreEqual(HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError), first.Message);
        Assert.AreEqual(CurlExitCode.Http2, second.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2FramingError, second.Message);
    }

    [TestMethod]
    public async Task ReadAsync_OnTheFirstStreamPastItsHeadAfterAnotherReadTheBadFrame_FailsWithTheShutDown()
    {
        HpackEncoder server = new();
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: null, server, UnfinishedHead(server, 1), DataOnStreamZero);
        _ = await upload.ReadAsync(new byte[256], CancellationToken.None);
        HttpTransferException read = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(other));

        HttpTransferException first = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(upload));

        Assert.AreEqual(HttpTransferMessages.Http2FramingError, read.Message);
        Assert.AreEqual(HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError), first.Message);
    }

    [TestMethod]
    public async Task WriteAsync_OnTheSecondStreamAfterTheFirstReadTheBadFrame_FailsWithTheFramingError()
    {
        (Http2StreamConnection upload, Http2StreamConnection other) = await StartTwoAsync(bodyLength: 3, DataOnStreamZero);
        _ = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(upload));

        HttpTransferException written = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            () => other.WriteAsync("abc"u8.ToArray(), CancellationToken.None).AsTask());

        Assert.AreEqual(HttpTransferMessages.Http2FramingError, written.Message);
    }

    [TestMethod]
    [DataRow(1, false, false, DisplayName = "the first stream is named and reads next")]
    [DataRow(1, false, true, DisplayName = "the first stream is named and writes next")]
    [DataRow(3, true, false, DisplayName = "the reading stream is named")]
    public async Task AnInvalidFrame_GivesTheNamedStreamItsMessage(int namedStreamId, bool isReaderNamed, bool writes)
    {
        byte[] zeroWindowUpdate = [0, 0, 4, 8, 0, 0, 0, 0, (byte)namedStreamId, 0, 0, 0, 0];
        (Http2StreamConnection upload, Http2StreamConnection reader) = await StartTwoAsync(bodyLength: 6, zeroWindowUpdate);
        HttpTransferException read = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadToEndAsync(reader));

        HttpTransferException other = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            if (writes)
            {
                await upload.WriteAsync("abc"u8.ToArray(), CancellationToken.None);
            }

            _ = await ReadToEndAsync(upload);
        });

        (HttpTransferException named, HttpTransferException unnamed) = isReaderNamed ? (read, other) : (other, read);
        Assert.AreEqual(CurlExitCode.Http2Stream, named.ExitCode);
        StringAssert.Contains(named.Message, $"[{namedStreamId}] received invalid frame: FRAME[WINDOW_UPDATE");
        Assert.AreEqual(CurlExitCode.Http2, unnamed.ExitCode);
        Assert.AreEqual(isReaderNamed ? HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError) : HttpTransferMessages.Http2FramingError, unnamed.Message);
    }

    private static readonly byte[] DataOnStreamZero = [0, 0, 1, 0, 0, 0, 0, 0, 0, 1];

    private static byte[] Reset(Http2ErrorCode errorCode) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, errorCode));

    private static byte[] UnfinishedHead(HpackEncoder server, int streamId) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(streamId, server.Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true));

    private static byte[] Head(HpackEncoder server, int streamId) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(streamId, server.Encode([new(":status", "200")]), isEndStream: true, isEndHeaders: true));

    private static Task<(Http2StreamConnection Upload, Http2StreamConnection Other)> StartTwoAsync(long? bodyLength, byte[] reset) =>
        StartTwoAsync(bodyLength, new HpackEncoder(), reset);

    /// <summary>Starts an upload on stream 1 and a GET on stream 3, whose response comes after <paramref name="framesForTheUpload" />.</summary>
    private static async Task<(Http2StreamConnection Upload, Http2StreamConnection Other)> StartTwoAsync(long? bodyLength, HpackEncoder server, params byte[][] framesForTheUpload)
    {
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. framesForTheUpload.SelectMany(frame => frame),
            .. Head(server, 3),
        ];
        Http2Session session = new(new ScriptedConnection(served, 65536));
        Http2StreamConnection upload = (Http2StreamConnection)session.CreateStream("http", bodyLength, ignoresBody: false);
        await upload.WriteAsync("PUT /up HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        Http2StreamConnection other = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await other.WriteAsync("GET /x HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return (upload, other);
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
}

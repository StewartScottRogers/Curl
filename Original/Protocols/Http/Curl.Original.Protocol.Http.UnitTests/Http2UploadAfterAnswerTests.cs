using System.Net.Sockets;
using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7417: a status under 300 that ends an HTTP/2 response does not end the upload, which curl 8.24.0 sends on until it
/// is sent or the server resets the stream or the connection ends. The body is longer than the window, so the rest of it can
/// go only after the answer has been taken.
/// </summary>
[TestClass]
public sealed class Http2UploadAfterAnswerTests
{
    private const int BodyLength = 200_000;

    private const int Window = 65_535;

    private readonly PushedBytesConnection peer = new();

    private readonly HpackEncoder server = new();

    private readonly Http2Session session;

    public Http2UploadAfterAnswerTests()
    {
        session = new Http2Session(peer);
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));
    }

    [TestMethod]
    [DataRow("200", BodyLength, DisplayName = "a 200 lets the whole body go")]
    [DataRow("413", Window, DisplayName = "a 413 cuts it at the window")]
    public async Task WriteAsync_TheAnswerEndsTheResponseBeforeTheWindowOpens_SendsWhatCurlSends(string status, int sent)
    {
        Http2StreamConnection upload = await StartAsync(BodyLength);
        Answer(status);
        OpenWindow();

        await upload.WriteAsync(new byte[BodyLength], CancellationToken.None);

        Assert.AreEqual(sent, await DataLengthWrittenAsync());
        Assert.AreEqual($"HTTP/2 {status} \r\n\r\nok\n", await ReadToEndAsync(upload));
    }

    [TestMethod]
    public async Task EndRequestAsync_AfterA200EndedTheResponse_EndsTheStream()
    {
        Http2StreamConnection upload = await StartAsync(bodyLength: null);
        Answer("200");
        OpenWindow();

        await upload.WriteAsync(new byte[BodyLength], CancellationToken.None);
        await upload.EndRequestAsync(CancellationToken.None);

        Assert.AreEqual(BodyLength, await DataLengthWrittenAsync());
        Assert.IsTrue(await IsStreamEndedByTheClientAsync());
    }

    [TestMethod]
    public async Task WriteAsync_A200ThenResetNoError_StopsAndGivesTheAnswer()
    {
        Http2StreamConnection upload = await StartAsync(BodyLength);
        Answer("200");
        Reset(Http2ErrorCode.NoError);
        OpenWindow();

        await upload.WriteAsync(new byte[BodyLength], CancellationToken.None);

        Assert.AreEqual(Window, await DataLengthWrittenAsync());
        Assert.AreEqual("HTTP/2 200 \r\n\r\nok\n", await ReadToEndAsync(upload));
    }

    [TestMethod]
    public async Task ReadAsync_A200ThenAResetWithAnError_GivesTheAnswerAndFailsWith92()
    {
        HttpTransferException failure = await FailureAfterTheAnswerAsync(() => Reset(Http2ErrorCode.InternalError));

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2StreamResetByServer(1, Http2ErrorCode.InternalError), failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_A200ThenTheConnectionCloses_GivesTheAnswerAndFailsWith18()
    {
        HttpTransferException failure = await FailureAfterTheAnswerAsync(peer.Close);

        Assert.AreEqual(CurlExitCode.PartialFile, failure.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_A200ThenTheConnectionIsReset_GivesTheAnswerAndFailsWith56()
    {
        HttpTransferException failure = await FailureAfterTheAnswerAsync(
            () => peer.Fail(new IOException("reset", new SocketException((int)SocketError.ConnectionReset))));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
    }

    private async Task<HttpTransferException> FailureAfterTheAnswerAsync(Action peerActs)
    {
        Http2StreamConnection upload = await StartAsync(BodyLength);
        Answer("200");
        peerActs();

        await upload.WriteAsync(new byte[BodyLength], CancellationToken.None);

        StringBuilder read = new();
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadIntoAsync(upload, read));
        Assert.AreEqual("HTTP/2 200 \r\n\r\nok\n", read.ToString());
        return failure;
    }

    private async Task<Http2StreamConnection> StartAsync(long? bodyLength)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", bodyLength, ignoresBody: false);
        await stream.WriteAsync("PUT /up HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return stream;
    }

    private void Answer(string status)
    {
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", status)]), isEndStream: false, isEndHeaders: true)));
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "ok\n"u8.ToArray(), isEndStream: true)));
    }

    private void Reset(Http2ErrorCode errorCode) => peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, errorCode)));

    private void OpenWindow()
    {
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(0, BodyLength)));
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(1, BodyLength)));
    }

    private static async Task<string> ReadToEndAsync(Http2StreamConnection stream)
    {
        StringBuilder read = new();
        await ReadIntoAsync(stream, read);
        return read.ToString();
    }

    private static async Task ReadIntoAsync(Http2StreamConnection stream, StringBuilder read)
    {
        byte[] buffer = new byte[256];
        int count;
        while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            read.Append(Encoding.Latin1.GetString(buffer, 0, count));
        }
    }

    private async Task<List<Http2Frame>> DataFramesWrittenAsync()
    {
        using MemoryStream frames = new(peer.Written[Http2Connection.ClientPreface.Length..]);
        List<Http2Frame> data = [];
        while (await Http2FrameCodec.ReadAsync(frames, Http2FrameCodec.DefaultMaximumFrameSize, CancellationToken.None) is { } frame)
        {
            if (frame.Type == Http2FrameType.Data)
            {
                data.Add(frame);
            }
        }

        return data;
    }

    private async Task<int> DataLengthWrittenAsync() => (await DataFramesWrittenAsync()).Sum(frame => frame.Payload.Length);

    private async Task<bool> IsStreamEndedByTheClientAsync() => ((await DataFramesWrittenAsync())[^1].Flags & Http2FrameFlags.EndStream) != 0;
}

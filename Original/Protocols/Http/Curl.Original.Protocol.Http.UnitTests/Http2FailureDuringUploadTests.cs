using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7235: a stream that fails while an upload waits for window, after a response head arrived, fails
/// at the read after that head, as curl 8.24.0 writes the head and reports its status in <c>%{http_code}</c>.
/// </summary>
[TestClass]
public sealed class Http2FailureDuringUploadTests
{
    private const int PastTheWindow = 100_000;

    [TestMethod]
    [DataRow("100", "HTTP/2 100 \r\n\r\n")]
    [DataRow("103", "HTTP/2 103 \r\n\r\n")]
    [DataRow("200", "HTTP/2 200 \r\n\r\n")]
    public async Task WriteAsync_ResetAfterAHead_FailsTheReadAfterThatHead(string status, string head)
    {
        HpackEncoder server = new();
        Http2StreamConnection upload = await StartUploadAsync(
            Head(server, status, isEndStream: false),
            Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError)));

        await upload.WriteAsync(new byte[PastTheWindow], CancellationToken.None);
        (string read, HttpTransferException failure) = await ReadToFailureAsync(upload);

        Assert.AreEqual(head, read);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2StreamResetByServer(1, Http2ErrorCode.InternalError), failure.Message);
    }

    [TestMethod]
    public async Task WriteAsync_AnInformationalHeadThatEndsTheStream_StopsSendingAndFailsTheReadAfterItsLines()
    {
        Http2StreamConnection upload = await StartUploadAsync(Head(new HpackEncoder(), "100", isEndStream: true));

        await upload.WriteAsync(new byte[PastTheWindow], CancellationToken.None);
        (string read, HttpTransferException failure) = await ReadToFailureAsync(upload);

        Assert.AreEqual("HTTP/2 100 \r\n", read);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }

    [TestMethod]
    public async Task WriteAsync_ResetBeforeAnyHead_FailsAtTheWrite()
    {
        Http2StreamConnection upload = await StartUploadAsync(
            Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError)));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            () => upload.WriteAsync(new byte[PastTheWindow], CancellationToken.None).AsTask());

        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }

    private static byte[] Head(HpackEncoder server, string status, bool isEndStream) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", status)]), isEndStream, isEndHeaders: true));

    private static async Task<Http2StreamConnection> StartUploadAsync(params byte[][] frames)
    {
        byte[] served = [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. frames.SelectMany(frame => frame)];
        Http2Session session = new(new ScriptedConnection(served, 65536));
        Http2StreamConnection upload = (Http2StreamConnection)session.CreateStream("http", PastTheWindow, ignoresBody: false);
        await upload.WriteAsync("PUT /up HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return upload;
    }

    private static async Task<(string Read, HttpTransferException Failure)> ReadToFailureAsync(Http2StreamConnection stream)
    {
        StringBuilder read = new();
        byte[] buffer = new byte[256];
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                read.Append(Encoding.Latin1.GetString(buffer, 0, count));
            }
        });
        return (read.ToString(), failure);
    }
}

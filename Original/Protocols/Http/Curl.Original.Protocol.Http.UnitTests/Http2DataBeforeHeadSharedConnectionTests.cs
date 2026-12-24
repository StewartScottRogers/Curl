using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7334: DATA before a head fails every transfer on a shared HTTP/2 connection at once, as curl 8.24.0 does,
/// although the server sends nothing more and does not close. A TLS server that closes on the GOAWAY without
/// close_notify must not turn a transfer's failure into the read's error.
/// </summary>
[TestClass]
public sealed class Http2DataBeforeHeadSharedConnectionTests
{
    private static readonly TimeSpan NoHang = TimeSpan.FromSeconds(30);

    [TestMethod]
    public async Task ReadAsync_DataBeforeTheSecondStreamsHead_FailsEveryWaitingStreamWithoutMoreBytes()
    {
        PushedBytesConnection connection = new();
        Http2Session session = new(connection);
        Http2StreamConnection first = await OpenAsync(session);
        Http2StreamConnection second = await OpenAsync(session);
        Http2StreamConnection third = await OpenAsync(session);
        Task<HttpTransferException> firstRead = ReadToFailureAsync(first);
        Task<HttpTransferException> thirdRead = ReadToFailureAsync(third);
        Task<HttpTransferException> secondRead = ReadToFailureAsync(second);

        connection.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));
        connection.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(3, "a"u8.ToArray(), isEndStream: true)));
        HttpTransferException[] failures = await Task.WhenAll(firstRead, secondRead, thirdRead).WaitAsync(NoHang);

        CollectionAssert.AreEqual(
            new[] { CurlExitCode.Http2, CurlExitCode.Http2, CurlExitCode.Http2 },
            failures.Select(failure => failure.ExitCode).ToArray());
        Assert.AreEqual(HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError), failures[0].Message);
        Assert.AreEqual(HttpTransferMessages.Http2FramingError, failures[1].Message);
        Assert.AreEqual(HttpTransferMessages.Http2FramingError, failures[2].Message);
    }

    private static async Task<Http2StreamConnection> OpenAsync(Http2Session session)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("https", 0, ignoresBody: false);
        await stream.WriteAsync("GET /a HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return stream;
    }

    private static Task<HttpTransferException> ReadToFailureAsync(Http2StreamConnection stream) =>
        Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            byte[] buffer = new byte[256];
            while (await stream.ReadAsync(buffer, CancellationToken.None) > 0)
            {
            }
        });
}

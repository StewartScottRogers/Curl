using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="Http2StreamConnection" />'s answer to a GOAWAY with an error that covers its stream, whose final head is in,
/// and that is fatal only because another stream on the connection has no head yet: the stream fails like a close after the
/// head (exit 16, the HTTP/2 framing error, as no body byte arrived), where one still without its head fails with exit 56.
/// </summary>
[TestClass]
public sealed class Http2GoAwayFinalHeadWithAnotherStreamHeadlessTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReadAsync_GoAwayWithAnErrorCoveringBothStreamsWhileTheSecondHasNoHead_FailsTheFirstThatHasItsFinalHeadAsClosed()
    {
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "200"), new("content-length", "10")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(3, Http2ErrorCode.InternalError, ReadOnlyMemory<byte>.Empty)),
        ];
        Http2Session session = new(new ScriptedConnection(served, 65536));
        Http2StreamConnection first = await StartAsync(session, "/first");
        _ = await StartAsync(session, "/second");
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 200 content-length 10, GOAWAY last 3 INTERNAL_ERROR; stream 3 has no head");
        byte[] buffer = new byte[256];

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            while (await first.ReadAsync(buffer, CancellationToken.None) > 0)
            {
            }
        });

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.Http2FramingError, failure.Message);
    }

    private static async Task<Http2StreamConnection> StartAsync(Http2Session session, string path)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes($"GET {path} HTTP/1.1\r\nHost: h\r\n\r\n"), CancellationToken.None);
        return stream;
    }
}

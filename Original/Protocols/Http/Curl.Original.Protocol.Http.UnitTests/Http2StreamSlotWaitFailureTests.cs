using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that a request waiting for a free HTTP/2 stream slot fails with the connection error read while it waits.
/// </summary>
[TestClass]
public sealed class Http2StreamSlotWaitFailureTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task WriteAsync_InvalidFrameWhileWaitingForAStreamSlot_FailsWithExit92()
    {
        byte[] scripted =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([new Http2Setting(Http2SettingIdentifier.MaxConcurrentStreams, 1)])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(new Http2Frame(Http2FrameType.Ping, Http2FrameFlags.None, 1, new byte[8])),
        ];
        Http2Session session = new(new ScriptedConnection(scripted, 65536));
        Http2StreamConnection first = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await first.WriteAsync("GET / HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        _ = await first.ReadAsync(new byte[256], CancellationToken.None);
        Http2StreamConnection second = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        Diagnostics.Arrange("server frames", "SETTINGS MAX_CONCURRENT_STREAMS 1, head of stream 1, PING on stream 1");

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            () => second.WriteAsync("GET / HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None).AsTask());

        Diagnostics.Act("exit code, message", $"{failure.ExitCode}, {failure.Message}");
        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
    }
}

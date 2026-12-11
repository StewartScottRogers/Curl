using Curl.Testing;

namespace Curl.Http2;

/// <summary>
/// Pins STD-420: a GOAWAY with an error code whose last stream ID covers a stream already receiving its body
/// lets that stream run to its END_STREAM, where one covering a stream with no body yet still fails.
/// </summary>
[TestClass]
public sealed class Std420GoAwayTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ReadStreamFrameAsync_ErrorGoAwayCoveringAStreamWithBody_LetsTheStreamFinish()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var (connection, _) = Connect(
            Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: false, isEndHeaders: true),
            Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: false),
            Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.InternalError, ReadOnlyMemory<byte>.Empty),
            Http2FrameFactory.CreateData(1, "def"u8.ToArray(), isEndStream: true));
        diagnostics.Arrange("peer frames", "HEADERS, DATA, GOAWAY last 1 INTERNAL_ERROR, DATA END_STREAM");
        var streamId = connection.OpenStream();
        await connection.WriteHeadersAsync(streamId, new byte[] { 0x82 }, isEndStream: true, CancellationToken.None);

        var frames = new List<Http2StreamFrame?>();
        for (var index = 0; index < 3; index++)
        {
            frames.Add(await connection.ReadStreamFrameAsync(CancellationToken.None));
        }

        diagnostics.Act("last frame is END_STREAM", frames[^1]?.IsEndStream);
        Assert.IsTrue(frames[^1]!.IsEndStream);
        Assert.AreEqual(Http2ErrorCode.InternalError, connection.PeerGoAway!.ErrorCode);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_ErrorGoAwayCoveringAStreamWithoutBody_ThrowsGoAway()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var (connection, _) = Connect(
            Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.InternalError, ReadOnlyMemory<byte>.Empty));
        diagnostics.Arrange("peer frames", "GOAWAY last 1 INTERNAL_ERROR with stream 1 open and no body");
        var streamId = connection.OpenStream();
        await connection.WriteHeadersAsync(streamId, new byte[] { 0x82 }, isEndStream: true, CancellationToken.None);

        var exception = await Assert.ThrowsExactlyAsync<Http2GoAwayException>(() => connection.ReadStreamFrameAsync(CancellationToken.None));

        diagnostics.Act("error code", exception.GoAway.ErrorCode);
        Assert.AreEqual(Http2ErrorCode.InternalError, exception.GoAway.ErrorCode);
    }

    private static (Http2Connection Connection, PeerStream Peer) Connect(params Http2Frame[] fromPeer)
    {
        PeerStream peer = new(Http2Test.Wire(fromPeer));
        return (new Http2Connection(peer), peer);
    }
}

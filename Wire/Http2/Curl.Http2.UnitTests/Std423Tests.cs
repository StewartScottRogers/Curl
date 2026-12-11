using Curl.Testing;
using static Curl.Http2.Http2FrameFactory;
using static Curl.Http2.Http2Test;

namespace Curl.Http2;

/// <summary>
/// Pins STD-423 on <see cref="Http2Connection" />: a WINDOW_UPDATE that overflows a stream's window and a
/// PING or SETTINGS on a stream are connection errors that name their frame, so the caller can report
/// them as curl 8.23.0 does; an overflow on the connection's own window names none.
/// </summary>
[TestClass]
public sealed class Std423Tests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ReadStreamFrameAsync_StreamWindowUpdateOverflow_NamesTheFrame()
    {
        var error = await ReadErrorAsync(CreateWindowUpdate(1, int.MaxValue), openStream: true);

        Assert.AreEqual(Http2ErrorCode.FlowControlError, error.ErrorCode);
        Assert.AreEqual(Http2FrameType.WindowUpdate, error.InvalidFrame?.Type);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_ConnectionWindowUpdateOverflow_NamesNoFrame()
    {
        var error = await ReadErrorAsync(CreateWindowUpdate(0, int.MaxValue), openStream: false);

        Assert.AreEqual(Http2ErrorCode.FlowControlError, error.ErrorCode);
        Assert.IsNull(error.InvalidFrame);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_PingOnAStream_NamesTheFrame()
    {
        var error = await ReadErrorAsync(new Http2Frame(Http2FrameType.Ping, Http2FrameFlags.None, 1, new byte[8]), openStream: true);

        Assert.AreEqual(Http2ErrorCode.ProtocolError, error.ErrorCode);
        Assert.AreEqual(Http2FrameType.Ping, error.InvalidFrame?.Type);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_SettingsOnAStream_NamesTheFrame()
    {
        var error = await ReadErrorAsync(new Http2Frame(Http2FrameType.Settings, Http2FrameFlags.None, 1, new byte[6]), openStream: true);

        Assert.AreEqual(Http2ErrorCode.ProtocolError, error.ErrorCode);
        Assert.AreEqual(Http2FrameType.Settings, error.InvalidFrame?.Type);
    }

    private async Task<Http2ProtocolException> ReadErrorAsync(Http2Frame frame, bool openStream)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var connection = new Http2Connection(new PeerStream(Wire(frame)));
        if (openStream)
        {
            _ = connection.OpenStream();
        }

        diagnostics.Arrange("peer frames", $"{frame.Type} on stream {frame.StreamId}");
        return await Assert.ThrowsExactlyAsync<Http2ProtocolException>(() => connection.ReadStreamFrameAsync(CancellationToken.None));
    }
}

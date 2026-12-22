using Curl.Testing;

namespace Curl.Http2;

/// <summary>
/// Pins STD-522: a GOAWAY closes only the streams above its last stream ID, and the connection is read on for the others.
/// </summary>
[TestClass]
public sealed class Std522GoAwayTests
{
    private static readonly byte[] StatusOk = [0x88];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError, false)]
    [DataRow(Http2ErrorCode.InternalError, true)]
    public async Task ReadStreamFrameAsync_GoAwayRefusingTheHighestStream_ClosesItAndReadsTheOthersOn(Http2ErrorCode code, bool sendsHeadsFirst)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        Http2Frame[] heads = [Head(1), Head(3)];
        var goAway = Http2FrameFactory.CreateGoAway(3, code, ReadOnlyMemory<byte>.Empty);
        Http2Frame[] ends = [Http2FrameFactory.CreateData(3, "b"u8.ToArray(), isEndStream: true), Http2FrameFactory.CreateData(1, "a"u8.ToArray(), isEndStream: true)];
        var connection = await ConnectAsync(3, sendsHeadsFirst ? [.. heads, goAway, .. ends] : [goAway, .. heads, .. ends]);
        diagnostics.Arrange("GOAWAY last 3 with streams 1, 3 and 5 open", $"{code}, heads first: {sendsHeadsFirst}");

        List<string> read = [];
        for (var index = 0; index < 5; index++)
        {
            read.Add(await ReadAsync(connection));
        }

        diagnostics.Act("read", string.Join(", ", read));
        Assert.AreEqual(1, read.Count(frame => frame == "GOAWAY"));
        CollectionAssert.AreEqual(new[] { "Data 3", "Data 1" }, read[^2..]);
        Assert.AreEqual(2, connection.OpenStreamCount, "streams 1 and 3 still have their requests to end");
    }

    [TestMethod]
    public async Task WriteDataAsync_OnAStreamTheGoAwayLeftUnprocessed_ThrowsTheGoAway()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var connection = await ConnectAsync(2, Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty));
        diagnostics.Arrange("peer frames", "GOAWAY last 1 NO_ERROR with streams 1 and 3 open");
        Assert.AreEqual("GOAWAY", await ReadAsync(connection));

        var refused = await Assert.ThrowsExactlyAsync<Http2GoAwayException>(() => connection.WriteDataAsync(3, new byte[1], isEndStream: true, CancellationToken.None));
        var sent = await connection.WriteDataAsync(1, new byte[1], isEndStream: true, CancellationToken.None);
        await connection.ResetStreamAsync(1, Http2ErrorCode.Cancel, CancellationToken.None);

        diagnostics.Act("ends the connection, bytes sent on stream 1", $"{refused.EndsConnection}, {sent}");
        Assert.IsFalse(refused.EndsConnection);
        Assert.AreEqual(1, sent);
        _ = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.WriteDataAsync(1, new byte[1], isEndStream: true, CancellationToken.None));
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_GoAwayBelowAStreamWhoseResponseEnded_LeavesItOpen()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var connection = await ConnectAsync(
            1,
            Http2FrameFactory.CreateHeaders(1, StatusOk, isEndStream: true, isEndHeaders: true),
            Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty));
        diagnostics.Arrange("peer frames", "HEADERS 1 END_STREAM, GOAWAY last 0 NO_ERROR, the request unfinished");

        var head = await connection.ReadStreamFrameAsync(CancellationToken.None);
        var end = await connection.ReadStreamFrameAsync(CancellationToken.None);

        diagnostics.Act("open streams", connection.OpenStreamCount);
        Assert.IsTrue(head!.IsEndStream);
        Assert.IsNull(end);
        Assert.AreEqual(1, connection.OpenStreamCount);
    }

    private static Http2Frame Head(int streamId) => Http2FrameFactory.CreateHeaders(streamId, StatusOk, isEndStream: false, isEndHeaders: true);

    private static async Task<string> ReadAsync(Http2Connection connection)
    {
        try
        {
            var frame = await connection.ReadStreamFrameAsync(CancellationToken.None);
            return $"{frame!.Type} {frame.StreamId}";
        }
        catch (Http2GoAwayException goAway) when (!goAway.EndsConnection)
        {
            return "GOAWAY";
        }
    }

    /// <summary>Gives a connection with <paramref name="streamCount" /> streams whose HEADERS are sent and whose requests are not ended.</summary>
    private static async Task<Http2Connection> ConnectAsync(int streamCount, params Http2Frame[] fromPeer)
    {
        Http2Connection connection = new(new PeerStream(Http2Test.Wire(fromPeer)));
        for (var opened = 0; opened < streamCount; opened++)
        {
            await connection.WriteHeadersAsync(connection.OpenStream(), new byte[] { 0x82 }, isEndStream: false, CancellationToken.None);
        }

        return connection;
    }
}

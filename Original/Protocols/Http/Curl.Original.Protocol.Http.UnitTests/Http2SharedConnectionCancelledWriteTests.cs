using System.Net;
using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// What a transfer that gives up on a write part way through a frame does to the others on its HTTP/2 connection: nothing. The
/// frame still goes out whole before anything else, and a frame it had taken for another stream is still handed on (BL-7234, ADR-1824).
/// </summary>
[TestClass]
public sealed class Http2SharedConnectionCancelledWriteTests
{
    /// <summary>The fourth byte of the client preface, where a frame has its type.</summary>
    private const byte Preface = (byte)' ';

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task WriteDataAsync_AfterAnotherStreamsWriteWasCancelledMidFrame_FollowsTheWholeFrame()
    {
        MidFrameStallingConnection connection = new() { StalledFrameType = (byte)Http2FrameType.Data };
        Http2Session session = new(connection);
        int cancelled = await StartStreamAsync(session, CancellationToken.None);
        int other = await StartStreamAsync(session, CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        Diagnostics.Arrange("peer", "stops reading half way through stream 1's DATA");

        Task<int> upload = session.WriteDataAsync(cancelled, new byte[100], isEndStream: true, cancellation.Token).AsTask();
        await connection.Stalled;
        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => upload);
        bool resetWaited = !session.ResetStreamAsync(cancelled, Http2ErrorCode.StreamClosed, CancellationToken.None).IsCompletedSuccessfully;
        Task<int> otherUpload = session.WriteDataAsync(other, new byte[50], isEndStream: true, CancellationToken.None).AsTask();
        bool otherWaited = !otherUpload.IsCompleted;
        connection.Resume();
        _ = await otherUpload;

        string frames = await FramesWrittenAsync(connection);
        Diagnostics.Act("frames written", frames);
        Assert.AreEqual("Settings 0, WindowUpdate 0, Headers 1, Headers 3, Data 1, RstStream 1, Data 3", frames);
        Assert.IsFalse(resetWaited, "The reset of a stalled stream waited for the peer.");
        Assert.IsTrue(otherWaited);
        Assert.AreEqual(Http2Settings.DefaultInitialWindowSize - 150, session.Frames.ConnectionSendWindow.Available);
        Assert.IsFalse(session.AcceptsNewStreams);
        Assert.IsTrue(session.TakesResets);
    }

    [TestMethod]
    [DataRow((byte)Http2FrameType.Headers, "Settings 0, WindowUpdate 0, Headers 1, RstStream 1, Headers 3", DisplayName = "in its HEADERS")]
    [DataRow(Preface, "Settings 0, WindowUpdate 0, Headers 1, RstStream 1, Headers 3", DisplayName = "in the preface")]
    public async Task StartStreamAsync_AfterAnotherStreamsStartWasCancelledMidFrame_FollowsTheWholeFrame(byte stalledFrameType, string expected)
    {
        MidFrameStallingConnection connection = new() { StalledFrameType = stalledFrameType };
        Http2Session session = new(connection);
        using CancellationTokenSource cancellation = new();
        Diagnostics.Arrange("peer", $"stops reading half way through the first write of type {stalledFrameType}");

        Task<int> first = StartStreamAsync(session, cancellation.Token);
        await connection.Stalled;
        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        Task<int> second = StartStreamAsync(session, CancellationToken.None);
        connection.Resume();
        _ = await second;

        string frames = await FramesWrittenAsync(connection);
        Diagnostics.Act("frames written", frames);
        Assert.AreEqual(expected, frames);
    }

    [TestMethod]
    public async Task ShutDownAsync_WhileACancelledWriteIsUnfinished_EndsAtOnceAndWritesNothingMore()
    {
        MidFrameStallingConnection connection = new() { StalledFrameType = (byte)Http2FrameType.Data };
        Http2Session session = new(connection);
        int streamId = await StartStreamAsync(session, CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        Task<int> upload = session.WriteDataAsync(streamId, new byte[100], isEndStream: true, cancellation.Token).AsTask();
        await connection.Stalled;
        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => upload);
        await session.ResetStreamAsync(streamId, Http2ErrorCode.StreamClosed, CancellationToken.None);
        int writtenBefore = connection.Written.Length;
        Diagnostics.Arrange("peer", "stops reading half way through DATA; its RST_STREAM waits behind");

        bool endedAtOnce = session.ShutDownAsync(CancellationToken.None).IsCompletedSuccessfully;
        connection.Resume();

        Diagnostics.Act("ended at once, bytes written since", $"{endedAtOnce}, {connection.Written.Length - writtenBefore}");
        Assert.IsTrue(endedAtOnce);
        Assert.AreEqual(writtenBefore, connection.Written.Length);
    }

    [TestMethod]
    public async Task ReadAsync_AfterTheStreamThatTookItsDataWasCancelled_GivesTheWholeBody()
    {
        HpackEncoder server = new();
        MidFrameStallingConnection connection = new();
        Http2Session session = new(connection);
        Http2StreamConnection cancelled = await GetAsync(session);
        Http2StreamConnection other = await GetAsync(session);
        connection.StalledFrameType = (byte)Http2FrameType.WindowUpdate;
        byte[] body = new byte[16384];
        foreach (Http2Frame frame in new[]
        {
            Http2FrameFactory.CreateSettings([]),
            Http2FrameFactory.CreateHeaders(3, server.Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true),
            Http2FrameFactory.CreateData(3, body, isEndStream: false),
            Http2FrameFactory.CreateData(3, body, isEndStream: false),
        })
        {
            connection.Push(Http2FrameCodec.Serialize(frame));
        }

        Diagnostics.Arrange("peer", "sends stream 3 32768 bytes, which stream 1's transfer takes, and does not take the WINDOW_UPDATE they call for");
        using CancellationTokenSource cancellation = new();

        Task<int> read = cancelled.ReadAsync(new byte[256], cancellation.Token).AsTask();
        await connection.Stalled;
        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => read);
        connection.Resume();
        connection.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(3, ReadOnlyMemory<byte>.Empty, isEndStream: true)));
        int length = await ReadToEndAsync(other);

        Diagnostics.Act("bytes stream 3 gave", length);
        Assert.AreEqual("HTTP/2 200 \r\n\r\n".Length + (2 * body.Length), length);
    }

    private static Task<int> StartStreamAsync(Http2Session session, CancellationToken cancellationToken) =>
        session.StartStreamAsync((Http2StreamConnection)session.CreateStream("http", 100, ignoresBody: false), [new(":method", "PUT")], isEndStream: false, cancellationToken).AsTask();

    // A receive rate this low leaves the stream's window at its first size, so 32768 bytes call for a WINDOW_UPDATE.
    private static async Task<Http2StreamConnection> GetAsync(Http2Session session)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        stream.ReceiveBytesPerSecond = 1000;
        await stream.WriteAsync("GET / HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return stream;
    }

    private static async Task<int> ReadToEndAsync(Http2StreamConnection stream)
    {
        byte[] buffer = new byte[4096];
        int length = 0;
        int count;
        while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            length += count;
        }

        return length;
    }

    private static async Task<string> FramesWrittenAsync(MidFrameStallingConnection connection)
    {
        byte[] written = connection.Written;
        Assert.AreEqual(Encoding.ASCII.GetString(Http2Connection.ClientPreface.Span), Encoding.ASCII.GetString(written, 0, Http2Connection.ClientPreface.Length));
        using MemoryStream stream = new(written[Http2Connection.ClientPreface.Length..]);
        List<string> frames = [];
        while (await Http2FrameCodec.ReadAsync(stream, Http2FrameCodec.DefaultMaximumFrameSize, CancellationToken.None) is { } frame)
        {
            frames.Add($"{frame.Type} {frame.StreamId}");
        }

        return string.Join(", ", frames);
    }

    /// <summary>
    /// Takes half of the first write of type <see cref="StalledFrameType" /> and the rest once <see cref="Resume" /> is called, as a
    /// peer that stops reading for a while does; a write made meanwhile lands behind the half, as on a real socket.
    /// </summary>
    private sealed class MidFrameStallingConnection : IConnection
    {
        private const int FrameTypeOffset = 3;

        private readonly PushedBytesConnection peer = new();

        private readonly TaskCompletionSource stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource resumed = new();

        /// <summary>Gets or sets the type of the first frame of the write that stalls; none does until it is set.</summary>
        public byte? StalledFrameType { get; set; }

        public Task Stalled => stalled.Task;

        public byte[] Written => peer.Written;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public void Push(byte[] bytes) => peer.Push(bytes);

        public void Resume() => resumed.SetResult();

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => peer.ReadAsync(buffer, cancellationToken);

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!Stalled.IsCompleted && buffer.Span[FrameTypeOffset] == StalledFrameType)
            {
                int half = buffer.Length / 2;
                await peer.WriteAsync(buffer[..half], cancellationToken);
                stalled.SetResult();
                await resumed.Task.WaitAsync(cancellationToken);
                buffer = buffer[half..];
            }

            await peer.WriteAsync(buffer, cancellationToken);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

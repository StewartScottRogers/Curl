using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// BL-7273: what an HTTP/2 download held by --limit-rate writes and counts, as curl 8.24.0 does at --limit-rate 1K.
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_Http2LimitRateHoldingTheFirstWriteAtMaxTime_WritesAndCounts8192Bytes()
    {
        PacedStream output = new(holdsFirstWrite: true);

        TransferResult result = await TimedOutHttp2DownloadAsync(output, 1024);

        Assert.AreEqual("Operation timed out after 1000 milliseconds with 8192 out of 300000 bytes received", result.ErrorMessage);
        Assert.AreEqual(8192, result.Report!.DownloadSize);
        CollectionAssert.AreEqual(new[] { 8192 }, output.UnsplitWrites);
        Assert.AreEqual(8192, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2LimitRateAfterTheFirstWrite_WritesPiecesOfAtMostTheRate()
    {
        PacedStream output = new(holdsFirstWrite: false);

        TransferResult result = await TimedOutHttp2DownloadAsync(output, 5000);

        Assert.AreEqual(16384, result.Report!.DownloadSize);
        CollectionAssert.AreEqual(new[] { 8192 }, output.UnsplitWrites);
        CollectionAssert.AreEqual(new[] { 5000, 3192 }, output.Writes);
    }

    private async Task<TransferResult> TimedOutHttp2DownloadAsync(PacedStream output, long rate)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        byte[] frames =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "200"), new("content-length", "300000")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, new byte[16384], isEndStream: false)),
        ];
        StalledConnection connection = new(frames, 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = output,
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, ReceiveBytesPerSecond = rate },
        };

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        // Either the held write or the server with no more to give, so a write made elsewise fails the test rather than hanging it.
        await Task.WhenAny(output.Held, connection.Stalled);
        time.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        return result;
    }

    /// <summary>An output that records each write, and whose unsplit write can be held, as <c>--limit-rate</c> holds it.</summary>
    private sealed class PacedStream(bool holdsFirstWrite) : MemoryStream, IUnsplitWriteStream
    {
        private readonly TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Held => held.Task;

        public List<int> UnsplitWrites { get; } = [];

        public List<int> Writes { get; } = [];

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Writes.Add(buffer.Length);
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public async ValueTask WriteUnsplitAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            UnsplitWrites.Add(buffer.Length);
            Write(buffer.Span);
            if (holdsFirstWrite)
            {
                held.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }
    }
}

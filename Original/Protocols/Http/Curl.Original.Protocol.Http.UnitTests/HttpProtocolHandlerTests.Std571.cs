using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// STD-571: what the counters hold when -m passes while a write is held, by --limit-rate or by flow control (BL-7048).
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassingWhileTheOutputHoldsAWrite_CountsTheBytesThatArrived()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HeldWriteStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = output,
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
        };

        Task<TransferResult> transfer = Handler(QueueConnector.For(new StalledConnection(System.Text.Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536))).ExecuteAsync(context).AsTask();
        await output.Held;
        time.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual("Operation timed out after 1000 milliseconds with 5 out of 100 bytes received", result.ErrorMessage);
        Assert.AreEqual(5, result.Report!.DownloadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2MaxTimePassingWhileFlowControlHoldsTheUpload_CountsWhatTheStreamWasGiven()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, Body = new BytesBody(new byte[1 << 20], "application/octet-stream") },
        };

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.IsGreaterThan(0, result.Report!.UploadSize);
        Assert.AreEqual(131072, result.Report.RequestSize);
    }

    /// <summary>An output whose first write never ends, as one <c>--limit-rate</c> holds.</summary>
    private sealed class HeldWriteStream : MemoryStream
    {
        private readonly TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Held => held.Task;

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            held.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }
}

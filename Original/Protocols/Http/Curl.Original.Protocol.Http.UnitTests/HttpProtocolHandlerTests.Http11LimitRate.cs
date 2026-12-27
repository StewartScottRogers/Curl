using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// BL-7385: what an HTTP/1.1 download held by --limit-rate writes and counts, as curl 8.24.0 does at --limit-rate 1K.
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_Http11LimitRateHoldingTheThirdWriteAtMaxTime_WritesAndCounts3072Bytes()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        NthWriteHeldStream output = new(heldWrite: 3);
        byte[] response = [.. Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 300000\r\n\r\n"), .. new byte[16384]];
        StalledConnection connection = new(response, 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = output,
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(3),
            Http = new HttpRequestOptions { ReceiveBytesPerSecond = 1024 },
        };

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        // The held write, or the server with no more to give, so a write made elsewise fails the test rather than hanging it.
        await Task.WhenAny(output.Held, connection.Stalled);
        time.Advance(TimeSpan.FromSeconds(3));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual("Operation timed out after 3000 milliseconds with 3072 out of 300000 bytes received", result.ErrorMessage);
        Assert.AreEqual(3072, result.Report!.DownloadSize);
        Assert.AreEqual(3072, output.Length);
    }

    /// <summary>An output whose <c>heldWrite</c>th write is held, as <c>--limit-rate</c> holds it, and which takes no write whole.</summary>
    private sealed class NthWriteHeldStream(int heldWrite) : MemoryStream
    {
        private readonly TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int writes;

        public Task Held => held.Task;

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.Span);
            if (++writes == heldWrite)
            {
                held.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }
    }
}

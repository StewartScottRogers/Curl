using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-175: a plugin transfer stopped by -m reports the bytes it already wrote, not 0 (ADR-1552).</summary>
[TestClass]
public sealed class FitnessExt175Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    [TestMethod]
    public async Task Execute_WhenCancelledMidBody_HasReportedEveryByteWrittenToTheOutput()
    {
        using CancellationTokenSource cancellation = new();
        MemoryStream written = new();
        RecordingProgress progress = new();
        HelperProtocolHandler handler = new(Programs, new ScriptedHelperProcessStarter(new CancellingHelperProcess("get\n\nok\n", "xxxxx", cancellation)));
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = written, Progress = progress, CancellationToken = cancellation.Token };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        Assert.AreEqual(5, written.Length);
        Assert.AreEqual(5, progress.Downloaded);
    }

    [TestMethod]
    public async Task Execute_WithABody_ReportsTheRunningTotalAfterEachChunk()
    {
        RecordingProgress progress = new();
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Progress = progress };

        TransferResult result = await new HelperProtocolHandler(Programs, new ScriptedHelperProcessStarter(new ScriptedHelperProcess("get\n\nok\nabc"))).ExecuteAsync(context);

        Assert.AreEqual(3, result.BytesTransferred);
        Assert.AreEqual(3, progress.Downloaded);
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public long Downloaded { get; private set; }

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded = bytesSoFar;

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }

    /// <summary>A helper whose body is sent, then the transfer is cancelled before the body ends, as -m does.</summary>
    private sealed class CancellingHelperProcess(string head, string body, CancellationTokenSource cancellation) : IHelperProcess
    {
        public Stream Input { get; } = new MemoryStream();

        public Stream Output { get; } = new CancellingStream(Encoding.UTF8.GetBytes(head + body), head.Length, cancellation);

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CancellingStream(byte[] bytes, int bodyStart, CancellationTokenSource cancellation) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position >= Length)
            {
                await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            return await base.ReadAsync(Position < bodyStart ? buffer[..1] : buffer, cancellationToken);
        }
    }
}

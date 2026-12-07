using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins that a <c>gs://</c> object download and upload tell the transfer's progress the bytes moved so far, so <c>-m</c> and <c>%{size_download}</c> count them (BL-6541).</summary>
[TestClass]
public sealed class FitnessDownloadProgressTests
{
    [TestMethod]
    public async Task ExecuteAsync_ObjectBodyArrivingInSeveralReads_ReportsARisingDownloadedTotalEndingAtTheBytesWritten()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(new string('x', 200_000)));
        MemoryStream output = new();
        RecordingProgress progress = new();

        TransferResult result = await RunAsync(connector, output, progress, upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200_000, output.Length);
        Assert.IsGreaterThan(1, progress.Downloaded.Count);
        CollectionAssert.AreEqual(progress.Downloaded.Order().Distinct().ToList(), progress.Downloaded);
        Assert.AreEqual(200_000L, progress.Downloaded[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Upload_ReportsTheBytesSent()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(string.Empty));
        RecordingProgress progress = new();

        await RunAsync(connector, new MemoryStream(), progress, new MemoryStream("abc"u8.ToArray()));

        CollectionAssert.AreEqual(new long[] { 3 }, progress.Uploaded);
    }

    private static async Task<TransferResult> RunAsync(QueuedGcsConnector connector, Stream output, RecordingProgress progress, Stream? upload)
    {
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://localhost:4443" : null);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bucket/key"),
            Output = output,
            Upload = upload,
            Progress = progress,
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public List<long> Downloaded { get; } = [];

        public List<long> Uploaded { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add(bytesSoFar);

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => Uploaded.Add(bytesSoFar);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

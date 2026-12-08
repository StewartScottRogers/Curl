using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>Pins that an <c>az://</c> blob and an <c>abfss://</c> Data Lake file download and upload tell the transfer's progress the bytes moved so far, so <c>-m</c> and <c>%{size_download}</c> count them (BL-6541).</summary>
[TestClass]
public sealed class FitnessDownloadProgressTests
{
    [TestMethod]
    [DataRow("az://account/container/blob")]
    [DataRow("abfss://fs@account/dir/file")]
    public async Task ExecuteAsync_BodyArrivingInSeveralReads_ReportsARisingDownloadedTotalEndingAtTheBytesWritten(string url)
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(new string('x', 200_000)));

        (TransferResult result, MemoryStream output, RecordingProgress progress) = await RunAsync(connector, url, upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200_000, output.Length);
        Assert.IsGreaterThan(1, progress.Downloaded.Count);
        CollectionAssert.AreEqual(progress.Downloaded.Order().Distinct().ToList(), progress.Downloaded);
        Assert.AreEqual(200_000L, progress.Downloaded[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobUploadShorterThanABlock_ReportsTheBytesSent()
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(string.Empty, status: "201 Created"));

        (_, _, RecordingProgress progress) = await RunAsync(connector, "az://account/container/blob", "abc");

        CollectionAssert.AreEqual(new long[] { 3 }, progress.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobUploadOfSeveralBlocks_ReportsTheBytesSentAfterEachBlock()
    {
        string created = QueuedAzureStorageConnector.Reply(string.Empty, status: "201 Created");
        QueuedAzureStorageConnector connector = new(created, created, created);

        (_, _, RecordingProgress progress) = await RunAsync(connector, "az://account/container/blob", "123456789A");

        CollectionAssert.AreEqual(new long[] { 8, 10 }, progress.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataLakeUploadOfSeveralBlocks_ReportsTheBytesSentAfterEachBlock()
    {
        string created = QueuedAzureStorageConnector.Reply(string.Empty, status: "201 Created");
        QueuedAzureStorageConnector connector = new(created, created, created, created);

        (_, _, RecordingProgress progress) = await RunAsync(connector, "abfss://fs@account/dir/file", "123456789A");

        CollectionAssert.AreEqual(new long[] { 8, 10 }, progress.Uploaded);
    }

    private static async Task<(TransferResult Result, MemoryStream Output, RecordingProgress Progress)> RunAsync(QueuedAzureStorageConnector connector, string url, string? upload)
    {
        MemoryStream output = new();
        RecordingProgress progress = new();
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_SAS_TOKEN" ? "sv=2025-01-05&sig=abc" : null, 8, 8);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Upload = upload is null ? null : new MemoryStream(System.Text.Encoding.UTF8.GetBytes(upload)),
            Progress = progress,
            TimeProvider = new FixedTimeProvider(),
        });
        return (result, output, progress);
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
        public override DateTimeOffset GetUtcNow() => new(2025, 1, 5, 0, 0, 0, TimeSpan.Zero);
    }
}

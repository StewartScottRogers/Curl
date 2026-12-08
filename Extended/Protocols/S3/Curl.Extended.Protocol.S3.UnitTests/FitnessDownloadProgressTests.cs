using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>Pins that an <c>s3://</c> object download and upload tell the transfer's progress the bytes moved so far, so <c>-m</c> and <c>%{size_download}</c> count them (BL-6541).</summary>
[TestClass]
public sealed class FitnessDownloadProgressTests
{
    [TestMethod]
    public async Task ExecuteAsync_ObjectBodyArrivingInSeveralReads_ReportsARisingDownloadedTotalEndingAtTheBytesWritten()
    {
        string body = new('x', 200_000);
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(body));
        MemoryStream output = new();
        RecordingProgress progress = new();

        TransferResult result = await RunAsync(connector, "s3://bucket/key", output, progress, upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200_000, output.Length);
        Assert.IsGreaterThan(1, progress.Downloaded.Count);
        CollectionAssert.AreEqual(progress.Downloaded.Order().Distinct().ToList(), progress.Downloaded);
        Assert.AreEqual(200_000L, progress.Downloaded[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadShorterThanAPart_ReportsTheBytesSent()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty, "ETag: \"x\"\r\n"));
        RecordingProgress progress = new();

        await RunAsync(connector, "s3://bucket/key", new MemoryStream(), progress, new MemoryStream("abc"u8.ToArray()));

        CollectionAssert.AreEqual(new long[] { 3 }, progress.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOfSeveralParts_ReportsTheBytesSentAfterEachPart()
    {
        QueuedS3Connector connector = new(
            QueuedS3Connector.Ok("<InitiateMultipartUploadResult><Bucket>bucket</Bucket><Key>k</Key><UploadId>u1</UploadId></InitiateMultipartUploadResult>"),
            QueuedS3Connector.Ok(string.Empty, "ETag: \"p1\"\r\n"),
            QueuedS3Connector.Ok(string.Empty, "ETag: \"p2\"\r\n"),
            QueuedS3Connector.Ok("<CompleteMultipartUploadResult><Key>k</Key></CompleteMultipartUploadResult>"));
        RecordingProgress progress = new();

        await RunAsync(connector, "s3://bucket/key", new MemoryStream(), progress, new MemoryStream("0123456789"u8.ToArray()), partSize: 8);

        CollectionAssert.AreEqual(new long[] { 8, 10 }, progress.Uploaded);
    }

    private static async Task<TransferResult> RunAsync(QueuedS3Connector connector, string url, Stream output, RecordingProgress progress, Stream? upload, int partSize = 5 * 1024 * 1024)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, partSize);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Upload = upload,
            Credentials = new NetworkCredential("AKID", "secret"),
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
        public override DateTimeOffset GetUtcNow() => new(2013, 5, 24, 0, 0, 0, TimeSpan.Zero);
    }
}

using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>Pins the fix for fitness finding EXT-161: an <c>s3://</c> listing whose server repeats a continuation token stops with exit 8 instead of looping, and counts the bytes it wrote.</summary>
[TestClass]
public sealed class FitnessExt161Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ListingRepeatsItsContinuationToken_FailsWithExit8NamingTheTokenAndCountsTheWrittenBytes()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(Page("k1", "same")), QueuedS3Connector.Ok(Page("k2", "same")));
        MemoryStream output = new();
        RecordingProgress progress = new();

        TransferResult result = await RunAsync(connector, output, progress);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("S3 server repeated the continuation token \"same\", so the listing cannot end", result.ErrorMessage);
        Assert.AreEqual(2, connector.Connections.Count);
        Assert.AreEqual(6, output.Length);
        CollectionAssert.AreEqual(new long[] { 3, 6 }, progress.Downloaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingChangesItsContinuationTokenEachPage_ListsEveryPage()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(Page("k1", "a")), QueuedS3Connector.Ok(Page("k2", "b")), QueuedS3Connector.Ok(Page("k3", null)));
        MemoryStream output = new();

        TransferResult result = await RunAsync(connector, output, new RecordingProgress());

        Assert.AreEqual((CurlExitCode.Ok, 9L), (result.ExitCode, result.BytesTransferred));
    }

    private static string Page(string key, string? token) =>
        $"<ListBucketResult><Contents><Key>{key}</Key><LastModified>2026-12-01T00:00:00.000Z</LastModified><ETag>\"e\"</ETag><Size>1</Size></Contents><IsTruncated>{(token is null ? "false" : "true")}</IsTruncated>{(token is null ? string.Empty : $"<NextContinuationToken>{token}</NextContinuationToken>")}</ListBucketResult>";

    private static async Task<TransferResult> RunAsync(QueuedS3Connector connector, Stream output, RecordingProgress progress)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 5 * 1024 * 1024);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("s3://bucket/loop/"),
            Output = output,
            Credentials = new NetworkCredential("AKID", "secret"),
            Progress = progress,
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public List<long> Downloaded { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add(bytesSoFar);

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2013, 5, 24, 0, 0, 0, TimeSpan.Zero);
    }
}

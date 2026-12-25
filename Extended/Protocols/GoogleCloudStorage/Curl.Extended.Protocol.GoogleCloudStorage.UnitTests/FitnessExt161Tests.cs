using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins the fix for fitness finding EXT-161: a <c>gs://</c> listing whose server repeats a continuation token stops with exit 8 instead of looping, and counts the bytes it wrote.</summary>
[TestClass]
public sealed class FitnessExt161Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ListingRepeatsItsContinuationToken_FailsWithExit8NamingTheTokenAndCountsTheWrittenBytes()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(Page("k1", "same")), QueuedGcsConnector.Ok(Page("k2", "same")));
        MemoryStream output = new();
        RecordingProgress progress = new();
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://localhost:4443" : null);

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bucket/loop/"),
            Output = output,
            Progress = progress,
            TimeProvider = new FixedTimeProvider(),
        });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Cloud Storage server repeated the continuation token \"same\", so the listing cannot end", result.ErrorMessage);
        Assert.AreEqual(2, connector.Connections.Count);
        Assert.AreEqual(6, output.Length);
        CollectionAssert.AreEqual(new long[] { 3, 6 }, progress.Downloaded);
    }

    private static string Page(string key, string token) =>
        $"<ListBucketResult><Contents><Key>{key}</Key><LastModified>2026-12-01T00:00:00.000Z</LastModified><ETag>\"e\"</ETag><Size>1</Size></Contents><IsTruncated>true</IsTruncated><NextContinuationToken>{token}</NextContinuationToken></ListBucketResult>";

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
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

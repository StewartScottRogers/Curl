using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>Pins the fix for fitness finding EXT-161: an <c>az://</c> or <c>abfss://</c> listing whose server repeats its marker or continuation token stops with exit 8 instead of looping, and counts the bytes it wrote.</summary>
[TestClass]
public sealed class FitnessExt161Tests
{
    [TestMethod]
    public async Task ExecuteAsync_BlobListingRepeatsItsMarker_FailsWithExit8NamingTheMarkerAndCountsTheWrittenBytes()
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(Blobs("p1", "same")), QueuedAzureStorageConnector.Reply(Blobs("p2", "same")));

        (TransferResult result, MemoryStream output, RecordingProgress progress) = await RunAsync(connector, "az://account/container/loop/");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Azure Storage server repeated the marker \"same\", so the listing cannot end", result.ErrorMessage);
        Assert.AreEqual(2, connector.Connections.Count);
        Assert.AreEqual(6, output.Length);
        CollectionAssert.AreEqual(new long[] { 3, 6 }, progress.Downloaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_PathListingRepeatsItsContinuation_FailsWithExit8NamingTheTokenAndCountsTheWrittenBytes()
    {
        QueuedAzureStorageConnector connector = new(
            QueuedAzureStorageConnector.Reply("""{"paths":[{"name":"p1","contentLength":"1"}]}""", "x-ms-continuation: same\r\n"),
            QueuedAzureStorageConnector.Reply("""{"paths":[{"name":"p2","contentLength":"1"}]}""", "x-ms-continuation: same\r\n"));

        (TransferResult result, MemoryStream output, RecordingProgress progress) = await RunAsync(connector, "abfss://fs@account/loop/");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Azure Storage server repeated the continuation token \"same\", so the listing cannot end", result.ErrorMessage);
        Assert.AreEqual(2, connector.Connections.Count);
        Assert.AreEqual(6, output.Length);
        CollectionAssert.AreEqual(new long[] { 3, 6 }, progress.Downloaded);
    }

    private static string Blobs(string name, string marker) =>
        $"<EnumerationResults ContainerName=\"container\"><Blobs><Blob><Name>{name}</Name><Properties><Last-Modified>Wed, 09 Sep 2009 09:20:02 GMT</Last-Modified><Etag>0x1</Etag><Content-Length>1</Content-Length></Properties></Blob></Blobs><NextMarker>{marker}</NextMarker></EnumerationResults>";

    private static async Task<(TransferResult Result, MemoryStream Output, RecordingProgress Progress)> RunAsync(QueuedAzureStorageConnector connector, string url)
    {
        MemoryStream output = new();
        RecordingProgress progress = new();
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_SAS_TOKEN" ? "sv=2025-01-05&sig=abc" : null, 8, 8);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Progress = progress,
            TimeProvider = new FixedTimeProvider(),
        });
        return (result, output, progress);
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
        public override DateTimeOffset GetUtcNow() => new(2025, 1, 5, 0, 0, 0, TimeSpan.Zero);
    }
}

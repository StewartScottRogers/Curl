using System.Text;
using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Extended.Protocol.OciRegistry.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>Pins that an <c>oci://</c> pull and push tell the transfer's progress the bytes written and sent, so <c>-m</c> and <c>%{size_download}</c> count them (BL-6541).</summary>
[TestClass]
public sealed class FitnessDownloadProgressTests
{
    private const string Manifest = """{"schemaVersion":2}""";

    [TestMethod]
    public async Task ExecuteAsync_ManifestPull_ReportsTheBytesWritten()
    {
        RecordingProgress progress = new();

        TransferResult result = await RunAsync(SequenceConnector.Respond("200 OK", Manifest), progress, upload: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new long[] { Manifest.Length }, progress.Downloaded);
        Assert.IsEmpty(progress.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_ManifestPush_ReportsTheBytesSent()
    {
        RecordingProgress progress = new();

        TransferResult result = await RunAsync(SequenceConnector.Respond("201 Created"), progress, new MemoryStream(Encoding.UTF8.GetBytes(Manifest)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new long[] { Manifest.Length }, progress.Uploaded);
    }

    private static async Task<TransferResult> RunAsync(RecordedConnection response, RecordingProgress progress, Stream? upload)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("oci://reg.example/alpine:3.20"),
            Output = new MemoryStream(),
            Upload = upload,
            Progress = progress,
        };
        return await new OciRegistryProtocolHandler(new SequenceConnector(response)).ExecuteAsync(context);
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
}

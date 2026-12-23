using Curl.Extended.Protocol.GoogleCloudStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage;

/// <summary>EXT-253 (ADR-1775): <c>--max-filesize</c> ends a <c>gs://</c> download with exit 63.</summary>
[TestClass]
public sealed class FitnessExt253Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ObjectLongerThanMaxFileSize_FailsWithExit63AndWritesNothing()
    {
        GcsProtocolHandler handler = new(new QueuedGcsConnector(QueuedGcsConnector.Ok("hello")), name => name == "STORAGE_EMULATOR_HOST" ? "http://emulator:4443" : null);
        MemoryStream output = new();

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("gs://bucket/k"), Output = output, MaxFileSize = 2 });

        Assert.AreEqual((CurlExitCode.FilesizeExceeded, "Maximum file size exceeded", 0L), (result.ExitCode, result.ErrorMessage, output.Length));
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }
}

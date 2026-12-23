using Curl.Extended.Protocol.AzureStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage;

/// <summary>EXT-253 (ADR-1775): <c>--max-filesize</c> ends an <c>az://</c> or <c>abfs://</c> download with exit 63.</summary>
[TestClass]
public sealed class FitnessExt253Tests
{
    [TestMethod]
    [DataRow("az://account/container/blob")]
    [DataRow("abfs://filesystem@account/file")]
    public async Task ExecuteAsync_BodyLongerThanMaxFileSize_FailsWithExit63AndWritesNothing(string url)
    {
        AzureStorageProtocolHandler handler = new(new QueuedAzureStorageConnector(QueuedAzureStorageConnector.Reply("hello")), _ => null, 8, AzureBlobOperations.MaxBlockCount);
        MemoryStream output = new();

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = output, MaxFileSize = 2, TimeProvider = TimeProvider.System });

        Assert.AreEqual((CurlExitCode.FilesizeExceeded, "Maximum file size exceeded", 0L), (result.ExitCode, result.ErrorMessage, output.Length));
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }
}

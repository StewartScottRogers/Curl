using System.Text;
using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>EXT-253 (ADR-1775): <c>--max-filesize</c> ends an <c>s3://</c> download or listing with exit 63.</summary>
[TestClass]
public sealed class FitnessExt253Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ObjectLongerThanMaxFileSize_FailsWithExit63AndWritesNothing()
    {
        (TransferResult result, string written) = await DownloadAsync("s3://bucket/k", QueuedS3Connector.Ok("hello"), 2);

        Assert.AreEqual((CurlExitCode.FilesizeExceeded, "Maximum file size exceeded", string.Empty), (result.ExitCode, result.ErrorMessage, written));
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingLongerThanMaxFileSize_FailsWithExit63()
    {
        string listing = "<ListBucketResult><IsTruncated>false</IsTruncated><Contents><Key>abcdef</Key><Size>1</Size><LastModified>2020-01-01T00:00:00Z</LastModified><ETag>e</ETag></Contents></ListBucketResult>";

        (TransferResult result, string written) = await DownloadAsync("s3://bucket/", QueuedS3Connector.Ok(listing), 2);

        Assert.AreEqual((CurlExitCode.FilesizeExceeded, string.Empty), (result.ExitCode, written));
    }

    [TestMethod]
    public async Task ExecuteAsync_ObjectWithinMaxFileSize_IsDownloaded()
    {
        (TransferResult result, string written) = await DownloadAsync("s3://bucket/k", QueuedS3Connector.Ok("hello"), 5);

        Assert.AreEqual((CurlExitCode.Ok, "hello"), (result.ExitCode, written));
    }

    private static async Task<(TransferResult Result, string Written)> DownloadAsync(string url, string response, long maxFileSize)
    {
        S3ProtocolHandler handler = new(new QueuedS3Connector(response), name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 8);
        MemoryStream output = new();

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = output, MaxFileSize = maxFileSize });

        return (result, Encoding.UTF8.GetString(output.ToArray()));
    }
}

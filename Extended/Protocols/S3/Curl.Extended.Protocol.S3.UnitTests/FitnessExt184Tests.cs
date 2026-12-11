using System.Net;
using System.Security.Cryptography;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>Pins the fix for fitness finding EXT-184 for <c>s3://</c>: a download or listing that fails after writing data reports the bytes written as its size, matching the output.</summary>
[TestClass]
public sealed class FitnessExt184Tests
{
    private const string ShortBody = "HTTP/1.1 200 OK\r\nContent-Length: 1000\r\n\r\nhundred";

    [TestMethod]
    public async Task ExecuteAsync_BodyEndsShort_FailsWithExit18ReportingTheBytesWritten()
    {
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedS3Connector(ShortBody), "s3://bkt/shortclean", output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual("transfer closed with 993 bytes remaining to read", result.ErrorMessage);
        Assert.AreEqual(7, result.BytesTransferred);
        Assert.AreEqual(7, result.Report?.DownloadSize);
        Assert.AreEqual(7, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ShortBodyUnderADeclaredHash_WritesNothingAndReportsNoBytes()
    {
        string headers = "Content-MD5: " + Convert.ToBase64String(MD5.HashData("hundred"u8)) + "\r\n";
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedS3Connector($"HTTP/1.1 200 OK\r\n{headers}Content-Length: 1000\r\n\r\nhundred"), "s3://bkt/shortclean", output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(0, result.BytesTransferred);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingRepeatsItsContinuationToken_ReportsTheBytesItWrote()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(Page("k1")), QueuedS3Connector.Ok(Page("k2")));
        MemoryStream output = new();

        TransferResult result = await RunAsync(connector, "s3://bkt/loop/", output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6, output.Length);
        Assert.AreEqual(6, result.BytesTransferred);
        Assert.AreEqual(6, result.Report?.DownloadSize);
    }

    private static string Page(string key) =>
        $"<ListBucketResult><Contents><Key>{key}</Key><LastModified>2026-12-01T00:00:00.000Z</LastModified><ETag>\"e\"</ETag><Size>1</Size></Contents><IsTruncated>true</IsTruncated><NextContinuationToken>same</NextContinuationToken></ListBucketResult>";

    private static async Task<TransferResult> RunAsync(QueuedS3Connector connector, string url, Stream output)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 5 * 1024 * 1024);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Credentials = new NetworkCredential("AKID", "secret"),
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2013, 5, 24, 0, 0, 0, TimeSpan.Zero);
    }
}

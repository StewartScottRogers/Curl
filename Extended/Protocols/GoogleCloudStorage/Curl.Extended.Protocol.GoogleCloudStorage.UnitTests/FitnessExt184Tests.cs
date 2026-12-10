using System.Security.Cryptography;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins the fix for fitness finding EXT-184 for <c>gs://</c>: a download or listing that fails after writing data reports the bytes written as its size, and a body that ends short is exit 18 as over https.</summary>
[TestClass]
public sealed class FitnessExt184Tests
{
    [TestMethod]
    public async Task ExecuteAsync_BodyEndsShort_FailsWithExit18ReportingTheBytesWritten()
    {
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedGcsConnector("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\n\r\nhundred"), "gs://bkt/shortclean", output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual("transfer closed with 993 bytes remaining to read", result.ErrorMessage);
        Assert.AreEqual(7, result.BytesTransferred);
        Assert.AreEqual(7, result.Report?.DownloadSize);
        Assert.AreEqual(7, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ShortBodyUnderADeclaredHash_WritesNothingAndReportsNoBytes()
    {
        string hash = "x-goog-hash: md5=" + Convert.ToBase64String(MD5.HashData("hundred"u8)) + "\r\n";
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedGcsConnector($"HTTP/1.1 200 OK\r\n{hash}Content-Length: 1000\r\n\r\nhundred"), "gs://bkt/shortclean", output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(0, result.BytesTransferred);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingRepeatsItsContinuationToken_ReportsTheBytesItWrote()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(Page("k1")), QueuedGcsConnector.Ok(Page("k2")));
        MemoryStream output = new();

        TransferResult result = await RunAsync(connector, "gs://bkt/loop/", output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6, output.Length);
        Assert.AreEqual(6, result.BytesTransferred);
        Assert.AreEqual(6, result.Report?.DownloadSize);
    }

    private static string Page(string key) =>
        $"<ListBucketResult><Contents><Key>{key}</Key><LastModified>2026-12-01T00:00:00.000Z</LastModified><ETag>\"e\"</ETag><Size>1</Size></Contents><IsTruncated>true</IsTruncated><NextContinuationToken>same</NextContinuationToken></ListBucketResult>";

    private static async Task<TransferResult> RunAsync(QueuedGcsConnector connector, string url, Stream output)
    {
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://localhost:4443" : null);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

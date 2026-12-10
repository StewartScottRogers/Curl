using System.Security.Cryptography;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>Pins the fix for fitness finding EXT-184 for <c>az://</c> and <c>abfss://</c>: a download or listing that fails after writing data reports the bytes written as its size, and a body that ends short is exit 18 as over https.</summary>
[TestClass]
public sealed class FitnessExt184Tests
{
    [TestMethod]
    [DataRow("az://account/container/shortclean")]
    [DataRow("abfss://fs@account/shortclean")]
    public async Task ExecuteAsync_BodyEndsShort_FailsWithExit18ReportingTheBytesWritten(string url)
    {
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedAzureStorageConnector("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\n\r\nhundred"), url, output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual("transfer closed with 993 bytes remaining to read", result.ErrorMessage);
        Assert.AreEqual(7, result.BytesTransferred);
        Assert.AreEqual(7, result.Report?.DownloadSize);
        Assert.AreEqual(7, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ShortBodyUnderADeclaredHash_WritesNothingAndReportsNoBytes()
    {
        string hash = "Content-MD5: " + Convert.ToBase64String(MD5.HashData("hundred"u8)) + "\r\n";
        MemoryStream output = new();

        TransferResult result = await RunAsync(new QueuedAzureStorageConnector($"HTTP/1.1 200 OK\r\n{hash}Content-Length: 1000\r\n\r\nhundred"), "az://account/container/shortclean", output);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(0, result.BytesTransferred);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingRepeatsItsMarker_ReportsTheBytesItWrote()
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(Blobs("p1")), QueuedAzureStorageConnector.Reply(Blobs("p2")));
        MemoryStream output = new();

        TransferResult result = await RunAsync(connector, "az://account/container/loop/", output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6, output.Length);
        Assert.AreEqual(6, result.BytesTransferred);
        Assert.AreEqual(6, result.Report?.DownloadSize);
    }

    private static string Blobs(string name) =>
        $"<EnumerationResults ContainerName=\"container\"><Blobs><Blob><Name>{name}</Name><Properties><Last-Modified>Wed, 09 Sep 2009 09:20:02 GMT</Last-Modified><Etag>0x1</Etag><Content-Length>1</Content-Length></Properties></Blob></Blobs><NextMarker>same</NextMarker></EnumerationResults>";

    private static async Task<TransferResult> RunAsync(QueuedAzureStorageConnector connector, string url, Stream output)
    {
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_SAS_TOKEN" ? "sv=2025-01-05&sig=abc" : null, 8, 8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2025, 1, 5, 0, 0, 0, TimeSpan.Zero);
    }
}

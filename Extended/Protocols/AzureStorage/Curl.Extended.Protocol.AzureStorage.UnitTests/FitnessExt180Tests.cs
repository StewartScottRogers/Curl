using System.Security.Cryptography;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>Pins that an <c>az://</c> blob and an <c>abfss://</c> file download whose body contradicts a hash Azure Storage declares fails with exit 8 and writes nothing (EXT-180, BL-6585, ADR-1566).</summary>
[TestClass]
public sealed class FitnessExt180Tests
{
    private static readonly byte[] Original = "original-content\n"u8.ToArray();

    private static readonly byte[] Tampered = "tampered-content\n"u8.ToArray();

    [TestMethod]
    [DataRow("az://account/container/badmd5", "Content-MD5")]
    [DataRow("az://account/container/badmd5", "x-ms-blob-content-md5")]
    [DataRow("abfss://fs@account/badmd5", "Content-MD5")]
    public async Task ExecuteAsync_BodyContradictingTheDeclaredMd5_FailsWithExit8NamingTheHeaderAndWritesNothing(string url, string header)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(url, $"{header}: {Convert.ToBase64String(MD5.HashData(Original))}\r\n", Tampered);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.Contains($"does not match the hash Azure Storage declared in {header}", result.ErrorMessage ?? string.Empty);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    [DataRow("az://account/container/blob")]
    [DataRow("abfss://fs@account/file")]
    public async Task ExecuteAsync_BodyMatchingTheDeclaredMd5_WritesItAndExitsZero(string url)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(url, $"Content-MD5: {Convert.ToBase64String(MD5.HashData(Original))}\r\n", Original);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Original, output.ToArray());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Content-MD5: not base64!\r\n")]
    public async Task ExecuteAsync_NoUsableDeclaredHash_WritesTheBody(string headers)
    {
        (TransferResult result, MemoryStream output) = await RunAsync("az://account/container/blob", headers, Tampered);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    private static async Task<(TransferResult Result, MemoryStream Output)> RunAsync(string url, string headers, byte[] body)
    {
        QueuedAzureStorageConnector connector = new(QueuedAzureStorageConnector.Reply(Encoding.Latin1.GetString(body), headers));
        MemoryStream output = new();
        AzureStorageProtocolHandler handler = new(connector, name => name == "AZURE_STORAGE_SAS_TOKEN" ? "sv=2025-01-05&sig=abc" : null, 8, 8);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            TimeProvider = new FixedTimeProvider(),
        });
        return (result, output);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

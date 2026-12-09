using System.Security.Cryptography;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins that a <c>gs://</c> download whose body contradicts a hash Cloud Storage declares for the object fails with exit 8 and writes nothing (EXT-180, BL-6585, ADR-1566).</summary>
[TestClass]
public sealed class FitnessExt180Tests
{
    private static readonly byte[] Original = "original-content\n"u8.ToArray();

    private static readonly byte[] Tampered = "tampered-content\n"u8.ToArray();

    [TestMethod]
    public async Task ExecuteAsync_BodyContradictingTheDeclaredMd5_FailsWithExit8NamingTheHashAndWritesNothing()
    {
        (TransferResult result, MemoryStream output) = await RunAsync($"x-goog-hash: md5={Convert.ToBase64String(MD5.HashData(Original))}\r\n", Tampered);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.Contains("does not match the hash Cloud Storage declared in x-goog-hash md5", result.ErrorMessage ?? string.Empty);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyContradictingTheDeclaredCrc32c_FailsWithExit8()
    {
        string declared = $"x-goog-hash: crc32c={Crc32cOf(Original)},md5={Convert.ToBase64String(MD5.HashData(Tampered))}\r\n";

        (TransferResult result, MemoryStream output) = await RunAsync(declared, Tampered);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.Contains("x-goog-hash crc32c", result.ErrorMessage ?? string.Empty);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyMatchingTheDeclaredCrc32cAndMd5_WritesItAndExitsZero()
    {
        string declared = $"x-goog-hash: crc32c={Crc32cOf(Original)}, md5={Convert.ToBase64String(MD5.HashData(Original))}\r\n";

        (TransferResult result, MemoryStream output) = await RunAsync(declared, Original);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Original, output.ToArray());
    }

    [TestMethod]
    [DataRow("x-goog-hash: unknown=AAAA, nonsense, =AAAA\r\n")]
    [DataRow("")]
    public async Task ExecuteAsync_HashOfAnAlgorithmNotCheckedOrNoHash_WritesTheBody(string headers)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(headers, Tampered);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ObjectServedDecompressedFromAGzipStoredObject_IsNotCheckedAgainstTheStoredObjectsHash()
    {
        string declared = $"x-goog-hash: md5={Convert.ToBase64String(MD5.HashData(Original))}\r\nx-goog-stored-content-encoding: gzip\r\n";

        (TransferResult result, MemoryStream output) = await RunAsync(declared, Tampered);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ObjectServedAsStoredGzip_IsCheckedAgainstItsHash()
    {
        string declared = $"x-goog-hash: md5={Convert.ToBase64String(MD5.HashData(Original))}\r\nx-goog-stored-content-encoding: gzip\r\nContent-Encoding: gzip\r\n";

        (TransferResult result, _) = await RunAsync(declared, Tampered);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeOfTheObject_IsNotCheckedAgainstTheHashOfTheWholeObject()
    {
        (TransferResult result, MemoryStream output) = await RunAsync($"x-goog-hash: md5={Convert.ToBase64String(MD5.HashData(Original))}\r\n", Tampered, rangeText: "0-16");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    private static string Crc32cOf(byte[] content)
    {
        Crc32Checksum checksum = new(Crc32Checksum.CastagnoliPolynomial);
        checksum.Append(content);
        return Convert.ToBase64String(checksum.CurrentChecksum());
    }

    private static async Task<(TransferResult Result, MemoryStream Output)> RunAsync(string headers, byte[] body, string? rangeText = null)
    {
        QueuedGcsConnector connector = new($"HTTP/1.1 200 OK\r\n{headers}Content-Length: {body.Length}\r\n\r\n{Encoding.Latin1.GetString(body)}");
        MemoryStream output = new();
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://localhost:4443" : null);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bkt/badmd5"),
            Output = output,
            RangeText = rangeText,
            TimeProvider = new FixedTimeProvider(),
        });
        return (result, output);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

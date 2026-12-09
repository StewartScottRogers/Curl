using System.Net;
using System.Security.Cryptography;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>Pins that an <c>s3://</c> download whose body contradicts a hash S3 declares for the object fails with exit 8 and writes nothing (EXT-180, BL-6585, ADR-1561).</summary>
[TestClass]
public sealed class FitnessExt180Tests
{
    private static readonly byte[] Original = "original-content\n"u8.ToArray();

    private static readonly byte[] Tampered = "tampered-content\n"u8.ToArray();

    [TestMethod]
    [DataRow("Content-MD5", "md5", "Content-MD5")]
    [DataRow("ETag", "etag", "ETag")]
    [DataRow("x-amz-checksum-sha256", "sha256", "x-amz-checksum-sha256")]
    [DataRow("x-amz-checksum-sha1", "sha1", "x-amz-checksum-sha1")]
    [DataRow("x-amz-checksum-crc32", "crc32", "x-amz-checksum-crc32")]
    [DataRow("x-amz-checksum-crc32c", "crc32c", "x-amz-checksum-crc32c")]
    public async Task ExecuteAsync_BodyContradictingTheDeclaredHash_FailsWithExit8NamingTheHeaderAndWritesNothing(string header, string kind, string named)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(HeaderLine(header, kind, Original), Tampered);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.Contains($"does not match the hash S3 declared in {named}", result.ErrorMessage ?? string.Empty);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    [DataRow("Content-MD5", "md5")]
    [DataRow("ETag", "etag")]
    [DataRow("x-amz-checksum-sha256", "sha256")]
    [DataRow("x-amz-checksum-crc32c", "crc32c")]
    public async Task ExecuteAsync_BodyMatchingTheDeclaredHash_WritesItAndExitsZero(string header, string kind)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(HeaderLine(header, kind, Original), Original);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Original, output.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_EtagOfAnObjectStoredUnderAKmsKey_IsNotTakenForItsMd5()
    {
        string headers = HeaderLine("ETag", "etag", Original) + "x-amz-server-side-encryption: aws:kms\r\n";

        (TransferResult result, MemoryStream output) = await RunAsync(headers, Tampered);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    [TestMethod]
    [DataRow("ETag: \"d41d8cd98f00b204e9800998ecf8427e-3\"\r\n")]
    [DataRow("x-amz-checksum-sha256: AAAA-3\r\n")]
    public async Task ExecuteAsync_MultipartChecksumCoveringThePartsNotTheObject_IsNotChecked(string headers)
    {
        (TransferResult result, MemoryStream output) = await RunAsync(headers, Tampered);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeOfTheObject_IsNotCheckedAgainstTheHashOfTheWholeObject()
    {
        (TransferResult result, MemoryStream output) = await RunAsync(HeaderLine("Content-MD5", "md5", Original), Tampered, rangeText: "0-16");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Tampered, output.ToArray());
    }

    private static string HeaderLine(string header, string kind, byte[] content) => header + ": " + kind switch
    {
        "md5" => Convert.ToBase64String(MD5.HashData(content)),
        "etag" => "\"" + Convert.ToHexStringLower(MD5.HashData(content)) + "\"",
        "sha256" => Convert.ToBase64String(SHA256.HashData(content)),
        "sha1" => Convert.ToBase64String(SHA1.HashData(content)),
        "crc32" => Convert.ToBase64String(Checksum(Crc32Checksum.Iso3309Polynomial, content)),
        _ => Convert.ToBase64String(Checksum(Crc32Checksum.CastagnoliPolynomial, content)),
    } + "\r\n";

    private static byte[] Checksum(uint polynomial, byte[] content)
    {
        Crc32Checksum checksum = new(polynomial);
        checksum.Append(content);
        return checksum.CurrentChecksum();
    }

    private static async Task<(TransferResult Result, MemoryStream Output)> RunAsync(string headers, byte[] body, string? rangeText = null)
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(System.Text.Encoding.Latin1.GetString(body), headers));
        MemoryStream output = new();
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 5 * 1024 * 1024);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("s3://bucket/badmd5"),
            Output = output,
            Credentials = new NetworkCredential("AKID", "secret"),
            RangeText = rangeText,
            TimeProvider = new FixedTimeProvider(),
        });
        return (result, output);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2013, 5, 24, 0, 0, 0, TimeSpan.Zero);
    }
}

using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>
/// EXT-252 (ADR-1775): S3 takes at most 10,000 parts, so an upload of known length is sent in parts large enough to fit, and
/// one of unknown length stops before part 10,001. The handler runs with an 8 byte part size, so no test sends gigabytes.
/// </summary>
[TestClass]
public sealed class FitnessExt252Tests
{
    private const string Initiate = "<InitiateMultipartUploadResult><Bucket>bucket</Bucket><Key>k</Key><UploadId>u1</UploadId></InitiateMultipartUploadResult>";

    [TestMethod]
    public async Task ExecuteAsync_UploadOfKnownLengthPastTenThousandParts_GrowsThePartSizeAndCompletes()
    {
        // 80,001 bytes are 10,001 parts of 8 bytes; in parts of 9 bytes they are 8,889.
        QueuedS3Connector connector = Connector(8_889, "<CompleteMultipartUploadResult/>");

        TransferResult result = await Handler(connector).ExecuteAsync(Context(new MemoryStream(new byte[80_001])));

        Assert.AreEqual((CurlExitCode.Ok, 80_001L), (result.ExitCode, result.BytesTransferred));
        Assert.AreEqual(8_889, PartsSentBy(connector));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOfUnknownLengthPastTenThousandParts_StopsAtTenThousand()
    {
        QueuedS3Connector connector = Connector(10_000, string.Empty);

        TransferResult result = await Handler(connector).ExecuteAsync(Context(new UnseekableStream(new byte[80_008])));

        Assert.AreEqual(CurlExitCode.UploadFailed, result.ExitCode);
        Assert.AreEqual("An S3 upload of unknown length needs more than 10000 parts of 8 bytes; upload a file, whose length is known", result.ErrorMessage);
        Assert.AreEqual(10_000, PartsSentBy(connector));
        Assert.StartsWith("DELETE /bucket/k?uploadId=u1 HTTP/1.1\r\n", connector.Connections[^1].Written);
    }

    [TestMethod]
    [DataRow(1L, 8_388_608)]
    [DataRow(83_886_080_000L, 8_388_608)]
    [DataRow(83_886_080_001L, 8_388_609)]
    [DataRow(5_497_558_138_880L, 549_755_814)]
    public void PartSizeFor_AKnownLength_KeepsItWithinTenThousandParts(long length, int expected)
    {
        int size = S3Operations.PartSizeFor(length, 8 * 1024 * 1024);

        Assert.AreEqual(expected, size);
        Assert.IsLessThanOrEqualTo(10_000L, (length + size - 1) / size);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadLongerThanTheLargestObject_IsRefusedBeforeAnyRequest()
    {
        QueuedS3Connector connector = new();

        TransferResult result = await Handler(connector).ExecuteAsync(Context(new EndlessLengthStream(5_497_558_138_881)));

        Assert.AreEqual(
            (CurlExitCode.UploadFailed, "An S3 object holds at most 5 TiB, and this upload is 5497558138881 bytes"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    private static int PartsSentBy(QueuedS3Connector connector) =>
        connector.Connections.Count(connection => connection.Written.Contains("partNumber=", StringComparison.Ordinal));

    private static QueuedS3Connector Connector(int parts, string completion) =>
        new([QueuedS3Connector.Ok(Initiate), .. Enumerable.Repeat(QueuedS3Connector.Ok(string.Empty, "ETag: \"e\"\r\n"), parts), QueuedS3Connector.Ok(completion)]);

    private static S3ProtocolHandler Handler(QueuedS3Connector connector) =>
        new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 8);

    private static TransferContext Context(Stream upload) => new() { Url = CurlUrl.Parse("s3://bucket/k"), Output = new MemoryStream(), Upload = upload };

    // States a length it never has to hold: the upload is refused before it is read.
    private sealed class EndlessLengthStream(long length) : MemoryStream
    {
        public override long Length => length;
    }

    private sealed class UnseekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}

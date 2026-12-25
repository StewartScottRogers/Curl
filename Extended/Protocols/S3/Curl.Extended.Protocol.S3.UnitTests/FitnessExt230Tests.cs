using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Pins that <c>-T</c> to <c>s3://bucket/key?query</c> keeps the query, so a sub-resource upload (PutObjectTagging) never
/// replaces the object, and that one large enough for a multipart upload is refused (EXT-230, BL-6983, ADR-1687).
/// </summary>
[TestClass]
public sealed class FitnessExt230Tests
{
    [TestMethod]
    public async Task ExecuteAsync_UploadWithASubResourceQuery_PutsToTheSubResource()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        TransferResult result = await ExecuteUploadAsync(connector, "s3://bkt/k?tagging", "<t/>");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Connections);
        Assert.StartsWith("PUT /bkt/k?tagging= HTTP/1.1\r\n", connector.Connections[0].Written);
        Assert.EndsWith("Content-Length: 4\r\n\r\n<t/>", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithAQuery_SendsAndSignsContentMd5()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        await ExecuteUploadAsync(connector, "s3://bkt/k?retention", "abc");

        // The MD5 of "abc" (RFC 1321, appendix A.5), in base64.
        Assert.Contains("content-md5: kAFQmDzST7DWlj99KOF/cg==\r\n", connector.Connections[0].Written);
        Assert.Contains("SignedHeaders=content-md5;host;", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithoutAQuery_SendsNoContentMd5()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        await ExecuteUploadAsync(connector, "s3://bkt/k?", "abc");

        Assert.StartsWith("PUT /bkt/k HTTP/1.1\r\n", connector.Connections[0].Written);
        Assert.DoesNotContain("content-md5", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithAQuery_SignsTheQuery()
    {
        QueuedS3Connector plain = new(QueuedS3Connector.Ok(string.Empty));
        QueuedS3Connector tagging = new(QueuedS3Connector.Ok(string.Empty));

        await ExecuteUploadAsync(plain, "s3://bkt/k", "<t/>");
        await ExecuteUploadAsync(tagging, "s3://bkt/k?tagging", "<t/>");

        Assert.AreNotEqual(SignatureOf(plain), SignatureOf(tagging));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithSeveralParameters_SendsThemAll()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        await ExecuteUploadAsync(connector, "s3://bkt/k?partNumber=1&uploadId=a%2Fb", "abc");

        Assert.StartsWith("PUT /bkt/k?partNumber=1&uploadId=a%2Fb HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    [DataRow("s3://bkt/k?tagging", "01234567")]
    [DataRow("s3://bkt/k?partNumber=1&uploadId=u", "0123456789")]
    public async Task ExecuteAsync_UploadOfAPartOrMoreWithAQuery_IsRefusedBeforeConnecting(string url, string content)
    {
        QueuedS3Connector connector = new();

        TransferResult result = await ExecuteUploadAsync(connector, url, content);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual("s3:// does not support a ?query on an upload of 8 bytes or more, which would be a multipart upload", result.ErrorMessage);
        Assert.IsEmpty(connector.Targets);
    }

    private static string SignatureOf(QueuedS3Connector connector) =>
        connector.Connections[0].Written.Split("Signature=")[1].Split('\r')[0];

    private static async Task<TransferResult> ExecuteUploadAsync(QueuedS3Connector connector, string url, string content)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("AKID", "secret"),
            Upload = new MemoryStream(Encoding.UTF8.GetBytes(content)),
        });
    }
}

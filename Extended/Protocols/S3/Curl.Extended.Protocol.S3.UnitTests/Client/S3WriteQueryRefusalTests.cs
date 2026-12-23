using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Pins that <c>-T</c> and <c>-X DELETE</c> send only a query the Amazon S3 API reference defines for them, and refuse any
/// other with exit 4 before connecting, so none can replace or delete the object itself (BL-7226, ADR-1819).
/// </summary>
[TestClass]
public sealed class S3WriteQueryRefusalTests
{
    [TestMethod]
    [DataRow("attributes")]
    [DataRow("versioning")]
    [DataRow("uploads")]
    [DataRow("restore")]
    [DataRow("select")]
    [DataRow("policy")]
    [DataRow("lifecycle")]
    [DataRow("partNumber=1")]
    [DataRow("uploadId=abc")]
    [DataRow("nonsense")]
    [DataRow("torrent")]
    [DataRow("versionId=v1")]
    [DataRow("Tagging")]
    [DataRow("tagging=x")]
    [DataRow("tagging&uploads")]
    [DataRow("tagging&acl")]
    [DataRow("tagging&versionId")]
    [DataRow("partNumber=1&uploadId")]
    [DataRow("partNumber&uploadId=u")]
    [DataRow("partNumber=1&uploadId=u&tagging")]
    [DataRow("uploadId=u&uploadId=v")]
    [DataRow("X-Amz-Copy-Source=%2Fb%2Fother")]
    public async Task ExecuteAsync_UploadWithAQueryS3DoesNotDefineForPut_IsRefusedBeforeConnecting(string query)
    {
        QueuedS3Connector connector = new();

        TransferResult result = await ExecuteAsync(connector, query, "abc", null);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, $"s3:// does not support ?{query} on an upload, which writes the object"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("retention")]
    [DataRow("legal-hold")]
    [DataRow("attributes")]
    [DataRow("versioning")]
    [DataRow("uploads")]
    [DataRow("restore")]
    [DataRow("select")]
    [DataRow("policy")]
    [DataRow("lifecycle")]
    [DataRow("partNumber=1")]
    [DataRow("nonsense")]
    [DataRow("acl")]
    [DataRow("torrent")]
    [DataRow("versionId=00000000-0000-0000-0000-000000000000")]
    [DataRow("versionId")]
    [DataRow("versionid=v1")]
    [DataRow("versionId=a&versionId=b")]
    [DataRow("tagging=x")]
    [DataRow("tagging&versionId=00000000-0000-0000-0000-000000000000")]
    [DataRow("uploadId")]
    [DataRow("partNumber=1&uploadId=u")]
    public async Task ExecuteAsync_DeleteWithAQueryS3DoesNotDefineForDelete_IsRefusedBeforeConnecting(string query)
    {
        QueuedS3Connector connector = new();

        TransferResult result = await ExecuteAsync(connector, query, null, "DELETE");

        Assert.AreEqual((CurlExitCode.NotBuiltIn, $"s3:// does not support ?{query} on -X DELETE, which could delete the object"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("tagging=")]
    [DataRow("acl=")]
    [DataRow("retention=")]
    [DataRow("legal-hold=&versionId=v1")]
    [DataRow("partNumber=1&uploadId=u")]
    [DataRow("X-Amz-Algorithm=AWS4-HMAC-SHA256&X-Amz-Signature=abc&x-amz-checksum-crc32=AAAAAA%3D%3D&x-id=PutObject")]
    [DataRow("AWSAccessKeyId=AKID&Signature=abc&Expires=1")]
    [DataRow("tagging=&X-Amz-Signature=abc")]
    public async Task ExecuteAsync_UploadWithAQueryS3DefinesForPut_SendsIt(string query)
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok(string.Empty));

        TransferResult result = await ExecuteAsync(connector, query, "abc", null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.StartsWith($"PUT /bkt/k?{query} HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    [DataRow("versionId=v1")]
    [DataRow("versionId=null")]
    [DataRow("versionId=2f1b0ad6-9b1c-4f0e-8a55-0d6b0c7a1e11")]
    [DataRow("tagging=")]
    [DataRow("versionId=v1&tagging=")]
    [DataRow("uploadId=u")]
    [DataRow("X-Amz-Signature=abc&x-id=DeleteObject")]
    public async Task ExecuteAsync_DeleteWithAQueryS3DefinesForDelete_SendsIt(string query)
    {
        QueuedS3Connector connector = new("HTTP/1.1 204 No Content\r\n\r\n");

        TransferResult result = await ExecuteAsync(connector, query, null, "DELETE");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.StartsWith($"DELETE /bkt/k?{query} HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    private static async Task<TransferResult> ExecuteAsync(QueuedS3Connector connector, string query, string? content, string? method)
    {
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "http://minio:9000" : null, 8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("s3://bkt/k?" + query),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("AKID", "secret"),
            Upload = content is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(content)),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { CustomMethod = method },
        });
    }
}

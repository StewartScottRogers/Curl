using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>
/// Pins that <c>-T</c> to <c>gs://</c> sends only a query the XML API reference defines for a PUT to an object, and refuses
/// any other with exit 4 before connecting, so none can replace the object itself (BL-7227, ADR-1820).
/// </summary>
[TestClass]
public sealed class GcsUploadQueryRefusalTests
{
    [TestMethod]
    [DataRow("generation=5")]
    [DataRow("tagging")]
    [DataRow("cors")]
    [DataRow("lifecycle")]
    [DataRow("versioning")]
    [DataRow("encryption")]
    [DataRow("uploads")]
    [DataRow("nonsense")]
    [DataRow("ACL")]
    [DataRow("acl=x")]
    [DataRow("acl&retention")]
    [DataRow("acl&generation")]
    [DataRow("compose=x")]
    [DataRow("compose&generation=5")]
    [DataRow("partNumber=1")]
    [DataRow("uploadId=u")]
    [DataRow("partNumber=1&uploadId")]
    [DataRow("upload_id")]
    [DataRow("X-Goog-Copy-Source=%2Fb%2Fother")]
    [DataRow("x-amz-copy-source=%2Fb%2Fother")]
    public async Task ExecuteAsync_UploadWithAQueryTheXmlApiDoesNotDefineForPut_IsRefusedBeforeConnecting(string query)
    {
        QueuedGcsConnector connector = new();

        TransferResult result = await UploadAsync(connector, query);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, $"gs:// does not support ?{query} on an upload, which writes the object"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("acl=")]
    [DataRow("acl=&generation=5")]
    [DataRow("retention=")]
    [DataRow("compose=")]
    [DataRow("partNumber=1&uploadId=u")]
    [DataRow("upload_id=u")]
    [DataRow("userProject=p")]
    [DataRow("X-Goog-Algorithm=GOOG4-RSA-SHA256&X-Goog-Signature=abc")]
    [DataRow("X-Amz-Algorithm=AWS4-HMAC-SHA256&X-Amz-Signature=abc")]
    [DataRow("GoogleAccessId=a&Expires=1&Signature=abc")]
    public async Task ExecuteAsync_UploadWithAQueryTheXmlApiDefinesForPut_SendsIt(string query)
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(string.Empty));

        TransferResult result = await UploadAsync(connector, query);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.StartsWith($"PUT /bkt/k?{query} HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    private static async Task<TransferResult> UploadAsync(QueuedGcsConnector connector, string query)
    {
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "http://emulator:4443" : null);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bkt/k?" + query),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.UTF8.GetBytes("abc")),
        });
    }
}

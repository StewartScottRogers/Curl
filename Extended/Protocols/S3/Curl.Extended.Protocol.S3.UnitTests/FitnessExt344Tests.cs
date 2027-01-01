using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>EXT-344 (ADR-2048): an <c>s3://</c> URL that names a port ends with exit 3 before any connection.</summary>
[TestClass]
public sealed class FitnessExt344Tests
{
    [TestMethod]
    [DataRow("s3://localhost:9000/bkt/k", null)]
    [DataRow("s3://127.0.0.1:9999/b/k", "http://minio:9000")]
    [DataRow("s3://u:p@bucket:443/k", null)]
    [DataRow("s3://[::1]:9000/k", null)]
    public async Task ExecuteAsync_UrlNamesAPort_FailsWithExit3AndOpensNoConnection(string url, string? endpointUrl)
    {
        QueuedS3Connector connector = new();
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? endpointUrl : null, 8);

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() });

        Assert.AreEqual(
            (CurlExitCode.UrlMalformat, "An s3:// URL takes no port, its host is the bucket: name another server with AWS_ENDPOINT_URL"),
            (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual(0, connector.Targets.Count);
    }
}

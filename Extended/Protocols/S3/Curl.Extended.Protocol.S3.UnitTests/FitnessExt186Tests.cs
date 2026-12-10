using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>Pins that an <c>s3://</c> transfer's report names the endpoint it contacted, not the bucket (EXT-186, BL-6591, ADR-1587).</summary>
[TestClass]
public sealed class FitnessExt186Tests
{
    [TestMethod]
    public async Task ExecuteAsync_EndpointFromTheEnvironment_ReportsItsHostAndPort()
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok("data", string.Empty));
        S3ProtocolHandler handler = new(connector, name => name == "AWS_ENDPOINT_URL" ? "https://127.0.0.1:47001" : null, 5 * 1024 * 1024);

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("s3://bkt/k1"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("AKID", "secret"),
        });

        Assert.AreEqual("127.0.0.1", result.Report!.ServerHost);
        Assert.AreEqual(47001, result.Report.ServerPort);
    }
}

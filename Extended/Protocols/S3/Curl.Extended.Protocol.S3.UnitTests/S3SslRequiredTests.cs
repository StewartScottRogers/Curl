using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>BL-7105: under <c>--ssl-reqd</c> an <c>s3://</c> transfer opens no connection without TLS (ADR-1752).</summary>
[TestClass]
public sealed class S3SslRequiredTests
{
    [TestMethod]
    public async Task ExecuteAsync_SslRequiredAndHttpEndpoint_FailsWithExit64BeforeConnecting()
    {
        QueuedS3Connector connector = new();

        TransferResult result = await DownloadAsync(connector, "http://minio:9000", TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, "Requested SSL level failed: minio:9000 is not TLS, which --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("https://minio:9000", TransportSecurityLevel.Required)]
    [DataRow("http://minio:9000", TransportSecurityLevel.None)]
    [DataRow("http://minio:9000", TransportSecurityLevel.Try)]
    public async Task ExecuteAsync_TlsEndpointOrNotRequired_Connects(string endpoint, TransportSecurityLevel level)
    {
        QueuedS3Connector connector = new(QueuedS3Connector.Ok("hello"));

        TransferResult result = await DownloadAsync(connector, endpoint, level);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
    }

    private static ValueTask<TransferResult> DownloadAsync(IConnector connector, string endpoint, TransportSecurityLevel level) =>
        new S3ProtocolHandler(connector, name => name == "AWS_ENDPOINT_URL" ? endpoint : null, 8 * 1024 * 1024)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("s3://bucket/key"), Output = new MemoryStream(), SslLevel = level });
}

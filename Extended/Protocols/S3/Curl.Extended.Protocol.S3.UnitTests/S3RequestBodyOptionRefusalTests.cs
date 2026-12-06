using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>
/// Checks that a <c>s3://</c> transfer refuses the request-body options <c>-d</c>, <c>--data-binary</c>, <c>-F</c> and
/// <c>--json</c> with exit 4 and a message naming <c>-T</c>, before it connects, so the data is never silently dropped (ADR-1533).
/// </summary>
[TestClass]
public sealed class S3RequestBodyOptionRefusalTests
{
    private const string Url = "s3://bkt/obj";
    private const string ExpectedHeaderRefusal = "s3:// does not support -H; it signs its own request headers and sends no custom ones";
    private const string Expected = "s3:// does not support -d, --data-binary, -F or --json; it sends no request body, use -T to upload";

    [TestMethod]
    public async Task ExecuteAsync_PostData_FailsWithExit4NamingUploadBeforeConnecting()
    {
        QueuedS3Connector connector = new();

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = new byte[] { 1 } });

        Assert.AreEqual((CurlExitCode.NotBuiltIn, Expected), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_FormOrJsonBody_FailsWithExit4NamingUploadBeforeConnecting()
    {
        QueuedS3Connector connector = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Body = new BytesBody(new byte[] { 1 }, "application/json") },
        };

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(context);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, Expected), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomHeader_FailsWithExit4NamingHeaderOptionBeforeConnecting()
    {
        QueuedS3Connector connector = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["X-Custom: 1"] },
        };

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(context);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, ExpectedHeaderRefusal), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }
}

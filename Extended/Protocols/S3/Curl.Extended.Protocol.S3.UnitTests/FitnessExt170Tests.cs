using Curl.Extended.Protocol.S3.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3;

/// <summary>
/// Checks that a <c>s3://</c> transfer refuses <c>-z</c>, <c>-b</c>, <c>-A</c> and <c>-e</c> with exit 4 and a message
/// naming the option, before it connects, so the option is never silently dropped (EXT-170).
/// </summary>
[TestClass]
public sealed class FitnessExt170Tests
{
    [TestMethod]
    public async Task ExecuteAsync_TimeCondition_FailsWithExit4NamingTimeCondOptionBeforeConnecting()
    {
        QueuedS3Connector connector = new();

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(Context(null, new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince)));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "s3:// does not support -z/--time-cond;");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("-b/--cookie", "a=b", null, null)]
    [DataRow("-A/--user-agent", null, "ua/1", null)]
    [DataRow("-e/--referer", null, null, "http://ref/")]
    public async Task ExecuteAsync_CookieUserAgentOrReferer_FailsWithExit4NamingOptionBeforeConnecting(string option, string? cookie, string? userAgent, string? referer)
    {
        QueuedS3Connector connector = new();

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { CookieStrings = cookie, UserAgent = userAgent, Referer = referer }));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "s3:// does not support " + option + ";");
        Assert.IsEmpty(connector.Targets);
    }
    [TestMethod]
    public async Task ExecuteAsync_BearerToken_FailsWithExit2NamingBearerOptionBeforeConnecting()
    {
        QueuedS3Connector connector = new();

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { BearerToken = "TOK" }));

        Assert.AreEqual((CurlExitCode.FailedInit, "s3:// does not support --oauth2-bearer; it signs its own requests and sends no bearer token"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("s3", "s3://bkt/obj")]
    public async Task ExecuteAsync_AppendUpload_FailsWithExit4NamingAppendOptionBeforeConnecting(string scheme, string url)
    {
        QueuedS3Connector connector = new();
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Upload = new MemoryStream([1, 2, 3]), Append = true };

        TransferResult result = await new S3ProtocolHandler(connector, _ => null, 8).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, scheme + ":// does not support -a/--append;");
        Assert.IsEmpty(connector.Targets);
    }

    private static TransferContext Context(Curl.Protocol.Abstractions.HttpRequestOptions? http, TimeCondition? timeCondition = null) =>
        new() { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Http = http, TimeCondition = timeCondition };
}

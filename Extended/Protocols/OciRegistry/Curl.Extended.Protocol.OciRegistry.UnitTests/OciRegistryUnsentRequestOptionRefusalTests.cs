using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>
/// Checks that a <c>oci://</c> transfer refuses <c>-z</c>, <c>-b</c>, <c>-A</c> and <c>-e</c> with exit 4 and a message
/// naming the option, before it connects, so the option is never silently dropped (EXT-170).
/// </summary>
[TestClass]
public sealed class OciRegistryUnsentRequestOptionRefusalTests
{
    [TestMethod]
    public async Task ExecuteAsync_TimeCondition_FailsWithExit4NamingTimeCondOptionBeforeConnecting()
    {
        SequenceConnector connector = new();

        TransferResult result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(Context(null, new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince)));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "oci:// does not support -z/--time-cond;");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("-b/--cookie", "a=b", null, null)]
    [DataRow("-A/--user-agent", null, "ua/1", null)]
    [DataRow("-e/--referer", null, null, "http://ref/")]
    public async Task ExecuteAsync_CookieUserAgentOrReferer_FailsWithExit4NamingOptionBeforeConnecting(string option, string? cookie, string? userAgent, string? referer)
    {
        SequenceConnector connector = new();

        TransferResult result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { CookieStrings = cookie, UserAgent = userAgent, Referer = referer }));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "oci:// does not support " + option + ";");
        Assert.IsEmpty(connector.Targets);
    }
    [TestMethod]
    public async Task ExecuteAsync_BearerToken_FailsWithExit2NamingBearerOptionBeforeConnecting()
    {
        SequenceConnector connector = new();

        TransferResult result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { BearerToken = "TOK" }));

        Assert.AreEqual((CurlExitCode.FailedInit, "oci:// does not support --oauth2-bearer; it signs its own requests and sends no bearer token"), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("oci", "oci://registry.example/repo:tag")]
    public async Task ExecuteAsync_AppendUpload_FailsWithExit4NamingAppendOptionBeforeConnecting(string scheme, string url)
    {
        SequenceConnector connector = new();
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Upload = new MemoryStream([1, 2, 3]), Append = true };

        TransferResult result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, scheme + ":// does not support -a/--append;");
        Assert.IsEmpty(connector.Targets);
    }

    private static TransferContext Context(Curl.Protocol.Abstractions.HttpRequestOptions? http, TimeCondition? timeCondition = null) =>
        new() { Url = CurlUrl.Parse("oci://registry.example/repo:tag"), Output = new MemoryStream(), Http = http, TimeCondition = timeCondition };
}

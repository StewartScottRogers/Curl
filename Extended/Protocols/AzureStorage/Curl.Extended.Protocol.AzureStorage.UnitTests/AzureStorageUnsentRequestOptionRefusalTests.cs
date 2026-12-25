using Curl.Extended.Protocol.AzureStorage.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage;

/// <summary>
/// Checks that a <c>az://</c> transfer refuses <c>-z</c>, <c>-b</c>, <c>-A</c> and <c>-e</c> with exit 4 and a message
/// naming the option, before it connects, so the option is never silently dropped (EXT-170).
/// </summary>
[TestClass]
public sealed class AzureStorageUnsentRequestOptionRefusalTests
{
    [TestMethod]
    public async Task ExecuteAsync_TimeCondition_FailsWithExit4NamingTimeCondOptionBeforeConnecting()
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await new AzureStorageProtocolHandler(connector, _ => null, 8, 8).ExecuteAsync(Context(null, new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince)));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "az:// does not support -z/--time-cond;");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("-b/--cookie", "a=b", null, null)]
    [DataRow("-A/--user-agent", null, "ua/1", null)]
    [DataRow("-e/--referer", null, null, "http://ref/")]
    public async Task ExecuteAsync_CookieUserAgentOrReferer_FailsWithExit4NamingOptionBeforeConnecting(string option, string? cookie, string? userAgent, string? referer)
    {
        QueuedAzureStorageConnector connector = new();

        TransferResult result = await new AzureStorageProtocolHandler(connector, _ => null, 8, 8).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { CookieStrings = cookie, UserAgent = userAgent, Referer = referer }));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "az:// does not support " + option + ";");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("az", "az://acct/ctr/b")]
    [DataRow("abfs", "abfs://fs@acct/p")]
    [DataRow("abfss", "abfss://fs@acct/p")]
    public async Task ExecuteAsync_AppendUpload_FailsWithExit4NamingAppendOptionBeforeConnecting(string scheme, string url)
    {
        QueuedAzureStorageConnector connector = new();
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Upload = new MemoryStream([1, 2, 3]), Append = true };

        TransferResult result = await new AzureStorageProtocolHandler(connector, _ => null, 8, 8).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, scheme + ":// does not support -a/--append;");
        Assert.IsEmpty(connector.Targets);
    }

    private static TransferContext Context(Curl.Protocol.Abstractions.HttpRequestOptions? http, TimeCondition? timeCondition = null) =>
        new() { Url = CurlUrl.Parse("az://acct/ctr/b"), Output = new MemoryStream(), Http = http, TimeCondition = timeCondition };
}

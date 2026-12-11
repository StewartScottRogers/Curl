using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-199: a helper cannot be handed a bearer token or an Authorization header either, so the transfer is refused before it runs (ADR-1552).</summary>
[TestClass]
public sealed class FitnessExt199Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    private static async Task<(TransferResult Result, ScriptedHelperProcessStarter Starter)> RunAsync(HttpRequestOptions? http)
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Http = http };
        return (await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context), starter);
    }

    [TestMethod]
    public async Task Execute_WithABearerToken_FailsWithExit4NamingOauth2BearerAndStartsNothing()
    {
        (TransferResult result, ScriptedHelperProcessStarter starter) = await RunAsync(new HttpRequestOptions { BearerToken = "TOKEN123" });

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "--oauth2-bearer");
        Assert.IsFalse(result.ErrorMessage!.Contains("TOKEN123", StringComparison.Ordinal));
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithAnAuthorizationHeader_FailsWithExit4NamingTheHeaderAndStartsNothing()
    {
        (TransferResult result, ScriptedHelperProcessStarter starter) = await RunAsync(new HttpRequestOptions { Headers = ["authorization: Bearer X"] });

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "-H \"authorization: ...\"");
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithOnlyCredentialFreeHeadersOrNoHttpOptions_RunsTheHelper()
    {
        (TransferResult other, _) = await RunAsync(new HttpRequestOptions { Headers = ["Accept: x", "user-agent;"] });
        (TransferResult none, _) = await RunAsync(null);

        Assert.AreEqual(CurlExitCode.Ok, other.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, none.ExitCode);
    }

    // EXT-209 (ADR-1571's list): any other -H header may be a credential, and -b cookies authenticate as a key does.
    [TestMethod]
    [DataRow("X-Api-Key: K", "X-Api-Key")]
    [DataRow("Proxy-Authorization: Basic X", "Proxy-Authorization")]
    [DataRow("Cookie: s=1", "Cookie")]
    [DataRow("X-Tag;", "X-Tag")]
    public async Task Execute_WithAHeaderOffTheSafeList_FailsWithExit4NamingItAndStartsNothing(string header, string name)
    {
        (TransferResult result, ScriptedHelperProcessStarter starter) = await RunAsync(new HttpRequestOptions { Headers = ["Accept: x", header] });

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, $"-H \"{name}: ...\"");
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithCookieStringsOrACookieFile_FailsWithExit4NamingDashBAndStartsNothing()
    {
        foreach (HttpRequestOptions http in new[] { new HttpRequestOptions { CookieStrings = "s=1" }, new HttpRequestOptions { HasCookieFiles = true } })
        {
            (TransferResult result, ScriptedHelperProcessStarter starter) = await RunAsync(http);

            Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
            StringAssert.Contains(result.ErrorMessage, "cannot take -b");
            Assert.IsNull(starter.StartedProgram);
        }
    }
}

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
        StringAssert.Contains(result.ErrorMessage, "Authorization");
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithAnotherHeaderOrNoHttpOptions_RunsTheHelper()
    {
        (TransferResult other, _) = await RunAsync(new HttpRequestOptions { Headers = ["X-Tag: 1"] });
        (TransferResult none, _) = await RunAsync(null);

        Assert.AreEqual(CurlExitCode.Ok, other.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, none.ExitCode);
    }
}

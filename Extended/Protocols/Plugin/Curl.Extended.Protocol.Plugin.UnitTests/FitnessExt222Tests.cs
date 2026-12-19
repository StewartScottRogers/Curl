using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-222: a helper's refusal names the option the user gave, <c>--netrc-file</c> or <c>--dpop</c>, not <c>-u</c> or a DPoP header (ADR-1552).</summary>
[TestClass]
public sealed class FitnessExt222Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    private static async Task<TransferResult> RunAsync(TransferContext context)
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);
        Assert.IsNull(starter.StartedProgram);
        return result;
    }

    [TestMethod]
    public async Task Execute_WithCredentialsFromANetrcFile_FailsWithExit4NamingNetrcFile()
    {
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Credentials = new System.Net.NetworkCredential("nu", "NETRCSECRET") };

        TransferResult result = await RunAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "--netrc-file");
        Assert.IsFalse(result.ErrorMessage!.Contains("NETRCSECRET", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("DPoP: eyJ0eXAi")]
    [DataRow("dpop;")]
    public async Task Execute_WithADpopProofHeader_FailsWithExit4NamingDpop(string header)
    {
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Http = new HttpRequestOptions { Headers = [header] } };

        TransferResult result = await RunAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "cannot take --dpop:");
    }
}

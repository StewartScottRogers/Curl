using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-169: a helper cannot be handed a proxy or -u credentials, so the transfer is refused before it runs (ADR-1552).</summary>
[TestClass]
public sealed class FitnessExt169Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    [TestMethod]
    public async Task Execute_WithASelectedProxy_FailsWithExit97NamingTheProxyAndStartsNothing()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 28082, null) };

        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "127.0.0.1:28082");
        StringAssert.Contains(result.ErrorMessage, "--noproxy");
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithUserCredentials_FailsWithExit4NamingDashUAndStartsNothing()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferContext context = new() { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), Credentials = new System.Net.NetworkCredential("U", "PW") };

        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "-u");
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task Execute_WithCredentialsInTheUrl_RunsTheHelperWithTheUrlWithoutItsPassword()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferContext context = new() { Url = CurlUrl.Parse("demo://U:PW@host/x"), Output = new MemoryStream(), Credentials = new System.Net.NetworkCredential("U", "PW") };

        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("demo://U@host/x", starter.StartedUrl);
    }
}

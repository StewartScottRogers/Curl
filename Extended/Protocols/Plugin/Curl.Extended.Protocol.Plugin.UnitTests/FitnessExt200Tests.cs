using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// EXT-200: a URL's password never reaches the helper's command line, where a process list shows it, and the -u refusal no
/// longer sends users to put credentials in the URL (ADR-1597).
/// </summary>
[TestClass]
public sealed class FitnessExt200Tests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["r8ok"] = "/bin/curl-proto-r8ok" };

    [TestMethod]
    public async Task Execute_WithAPasswordInTheUrl_StartsTheHelperWithoutItAndSendsTheWholeUrlOnStandardInput()
    {
        ScriptedHelperProcess helper = new("get\n\nok\n");
        ScriptedHelperProcessStarter starter = new(helper);
        TransferContext context = new() { Url = CurlUrl.Parse("r8ok://bob:URLPASS@host/p"), Output = new MemoryStream() };

        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("r8ok://bob@host/p", starter.StartedUrl);
        StringAssert.Contains(helper.Received, "get r8ok://bob:URLPASS@host/p\n");
    }

    [TestMethod]
    public async Task Execute_WithDashUCredentials_RefusesWithoutSuggestingTheUrl()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        TransferContext context = new() { Url = CurlUrl.Parse("r8ok://host/p"), Output = new MemoryStream(), Credentials = new System.Net.NetworkCredential("bob", "s3cret") };

        TransferResult result = await new HelperProtocolHandler(Programs, starter).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual("r8ok:// cannot take credentials from -u, --netrc or --netrc-file: the curl-proto helper protocol has no channel for them", result.ErrorMessage);
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    [DataRow("r8ok://host/p", "r8ok://host/p")]
    [DataRow("r8ok://bob@host/p", "r8ok://bob@host/p")]
    [DataRow("r8ok://bob:@host/p", "r8ok://bob@host/p")]
    [DataRow("r8ok://bob:a:b@host:8080/p@q?x=1:2", "r8ok://bob@host:8080/p@q?x=1:2")]
    public void WithoutPassword_TakesOutOnlyThePassword(string typed, string expected) =>
        Assert.AreEqual(expected, HelperProtocolHandler.WithoutPassword(CurlUrl.Parse(typed)));
}

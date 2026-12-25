using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-262: credentials the URL does not write, from <c>-u</c> or netrc, are refused even when the URL names a user.</summary>
[TestClass]
public sealed class FitnessExt262Tests
{
    [TestMethod]
    [DataRow("demo://nu@h/p", "nu", "SECRET", CurlExitCode.NotBuiltIn)]
    [DataRow("demo://nu:old@h/p", "nu", "SECRET", CurlExitCode.NotBuiltIn)]
    [DataRow("demo://nu:old@h/p", "nu", "", CurlExitCode.NotBuiltIn)]
    [DataRow("demo://nu@h/p", "other", "", CurlExitCode.NotBuiltIn)]
    [DataRow("demo://h/p", "nu", "SECRET", CurlExitCode.NotBuiltIn)]
    [DataRow("demo://nu@h/p", "nu", "", CurlExitCode.Ok)]
    [DataRow("demo://n%40u:p%20w@h/p", "n@u", "p w", CurlExitCode.Ok)]
    [DataRow("demo://nu:%E9@h/p", "nu", "\u00E9", CurlExitCode.Ok)]
    public async Task Execute_Credentials_RunTheHelperOnlyWhenTheUrlWritesThem(string url, string user, string password, CurlExitCode expected)
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));
        HelperProtocolHandler handler = new(new Dictionary<string, string> { ["demo"] = "curl-proto-demo" }, starter);

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(user, password),
        });

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(expected == CurlExitCode.Ok, starter.StartedProgram is not null);
    }
}

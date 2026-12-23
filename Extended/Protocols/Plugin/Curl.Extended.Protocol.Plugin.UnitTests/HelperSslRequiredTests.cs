using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>BL-7105: a helper cannot be told to use TLS, so <c>--ssl-reqd</c> refuses it before it runs (ADR-1752).</summary>
[TestClass]
public sealed class HelperSslRequiredTests
{
    private static readonly IReadOnlyDictionary<string, string> Programs = new Dictionary<string, string> { ["demo"] = "/bin/curl-proto-demo" };

    [TestMethod]
    public async Task ExecuteAsync_SslRequired_FailsWithExit64AndStartsNothing()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));

        TransferResult result = await RunAsync(starter, TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, "Requested SSL level failed: demo:// cannot give the TLS --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsNull(starter.StartedProgram);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslTried_RunsTheHelper()
    {
        ScriptedHelperProcessStarter starter = new(new ScriptedHelperProcess("get\n\nok\n"));

        TransferResult result = await RunAsync(starter, TransportSecurityLevel.Try);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNotNull(starter.StartedProgram);
    }

    private static ValueTask<TransferResult> RunAsync(ScriptedHelperProcessStarter starter, TransportSecurityLevel level) =>
        new HelperProtocolHandler(Programs, starter)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("demo://host/x"), Output = new MemoryStream(), SslLevel = level });
}

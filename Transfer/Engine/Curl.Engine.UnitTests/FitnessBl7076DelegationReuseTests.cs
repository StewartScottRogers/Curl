using Curl.Cli;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins that a <c>-:</c>/<c>--next</c> option group reuses an earlier group's connection only when their
/// <c>--delegation</c> levels agree, as curl 8.24.0's <c>url.c</c> compares <c>gssapi_delegation</c> (BL-7076).
/// </summary>
[TestClass]
public sealed class FitnessBl7076DelegationReuseTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("none", "none", true)]
    [DataRow("always", "always", true)]
    [DataRow("none", "always", false)]
    [DataRow("always", "none", false)]
    [DataRow("policy", "always", false)]
    public async Task CreatePoolingConnector_ForALaterGroup_ReusesTheConnectionOnlyWithTheSameDelegation(string earlier, string later, bool reuses)
    {
        ScriptedConnector inner = new([]);
        await using ConnectionCache cache = new(TimeProvider.System);
        ConnectTarget target = new("bl7076.example", 80, false) { PoolScheme = "http" };
        ConnectResult first = await GroupPool(earlier, inner, cache).ConnectAsync(target, CancellationToken.None);
        first.Connection!.MarkReusable();
        await first.Connection.DisposeAsync();

        ConnectResult second = await GroupPool(later, inner, cache).ConnectAsync(target, CancellationToken.None);

        Diagnostics.Arrange("delegation", $"'{earlier}' then '{later}'");
        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
    }

    private static PoolingConnector GroupPool(string delegation, IConnector inner, ConnectionCache cache)
    {
        CommandLineParseResult parsed = CommandLineParser.Parse(["--delegation", delegation, "http://bl7076.example/"], _ => true);
        Assert.IsTrue(parsed.IsAccepted);
        return EngineComposition.CreatePoolingConnector(
            EasyOptionsFromCommandLine.ToolOptionsOf(parsed.Options),
            EasyOptionsFromCommandLine.NetworkOf(parsed.Options),
            EasyOptionsFromCommandLine.TlsOf(parsed.Options),
            EasyOptionsFromCommandLine.HttpOf(parsed.Options),
            EasyOptionsFromCommandLine.ProxyOf(parsed.Options),
            EasyOptionsFromCommandLine.AuthenticationOf(parsed.Options),
            inner,
            TimeProvider.System,
            cache);
    }
}

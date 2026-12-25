using Curl.Cli;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins that the pooling connectors of two <c>-:</c>/<c>--next</c> option groups that differ only
/// in their HTTP version option share an HTTP/1.x connection when both allow HTTP/1.x, as curl
/// 8.22.0 does (measured, BL-6115, ADR-1491).
/// </summary>
[TestClass]
public sealed class EngineCompositionHttpVersionReuseTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("", "--http1.1", true)]
    [DataRow("", "--http1.0", true)]
    [DataRow("--http1.0", "", true)]
    [DataRow("--http1.1", "", true)]
    [DataRow("--http1.1", "--http1.0", true)]
    [DataRow("--http1.1", "--http2", true)]
    [DataRow("", "--http2-prior-knowledge", false)]
    [DataRow("--http2-prior-knowledge", "", true)]
    [DataRow("--http2-prior-knowledge", "--http1.1", false)]
    public async Task CreatePoolingConnector_ForALaterGroupWithAnotherHttpVersion_ReusesTheConnectionOnlyWhenItsVersionIsAllowed(
        string earlier,
        string later,
        bool reuses)
    {
        ScriptedConnector inner = new([]);
        await using ConnectionCache cache = new(TimeProvider.System);
        ConnectTarget target = new("bl6115.example", 80, false) { PoolScheme = "http" };
        ConnectResult first = await GroupPool(earlier, inner, cache).ConnectAsync(target, CancellationToken.None);
        first.Connection!.MarkReusable();
        await first.Connection.DisposeAsync();

        ConnectResult second = await GroupPool(later, inner, cache).ConnectAsync(target, CancellationToken.None);

        Diagnostics.Arrange("groups", $"'{earlier}' then '{later}'");
        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
    }

    private static PoolingConnector GroupPool(string versionOption, IConnector inner, ConnectionCache cache)
    {
        string[] arguments = versionOption.Length == 0 ? ["http://bl6115.example/"] : [versionOption, "http://bl6115.example/"];
        CommandLineParseResult parsed = CommandLineParser.Parse(arguments, _ => true);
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

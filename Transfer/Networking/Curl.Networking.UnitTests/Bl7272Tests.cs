using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7272: curl 8.24.0 looks a <c>socks5://</c> destination up once its greeting is on the wire
/// and ends with exit 6 at once, without waiting for the proxy to answer (measured against a silent
/// loopback proxy).
/// </summary>
[TestClass]
public sealed class Bl7272Tests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task ConnectAsync_Socks5UnresolvableTargetBehindSilentProxy_FailsWithExit6AfterTheGreeting()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var proxyConnection = new StallingConnection();
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(System.Net.IPAddress.Parse("192.0.2.10")) { HostsWithNoAddress = new HashSet<string> { "x.test" } },
            new FakeTcpDialer { DialOutcome = _ => proxyConnection },
            new FakeTlsProvider(),
            new ManualTimeProvider());
        diagnostics.Arrange("proxy, target", "SOCKS5 that never answers, x.test which has no address");

        var result = await connector.ConnectAsync(
            new ConnectTarget("x.test", 80, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Socks5, "proxy.example", 1080, null), Events = events },
            TestContext.CancellationToken);

        diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        diagnostics.Assert("exit code", CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual("Could not resolve host: x.test", result.ErrorMessage);
    }
}

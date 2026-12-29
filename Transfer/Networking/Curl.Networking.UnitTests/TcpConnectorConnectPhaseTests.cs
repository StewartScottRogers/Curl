using System.Net;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The connector tells <see cref="ConnectTarget.PhaseProgress" /> what it waits for, so the caller words a time limit
/// that ends the connect without waiting for its answer (BL-7551, ADR-2019).
/// </summary>
[TestClass]
public sealed class TcpConnectorConnectPhaseTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private static readonly ConnectTarget Direct = new("example.test", 443, UseTls: true);

    [TestMethod]
    public async Task ConnectAsync_StallingWhileResolving_LeavesThePhaseAtResolvingName()
    {
        var resolver = new FakeDnsResolver(IPAddress.Loopback) { ExceptionToThrow = new OperationCanceledException() };
        ConnectPhaseProgress progress = new();
        var connector = new TcpConnector(resolver, new FakeTcpDialer(), new FakeTlsProvider(), new ManualTimeProvider());

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectAsync(Direct with { PhaseProgress = progress }, CancellationToken.None));

        Assert.AreEqual(ConnectPhase.ResolvingName, progress.Phase);
    }

    [TestMethod]
    public async Task ConnectAsync_DohServerNeverAnswers_LeavesThePhaseAtResolvingNameOverHttps()
    {
        var time = new ManualTimeProvider();
        var resolver = new DohDnsResolver(new NeverAnsweringConnector(() => time.Advance(1000)), new Uri("https://127.0.0.1:21800/dns-query"));

        var phase = await PhaseAtTheLimitAsync(new TcpConnector(resolver, new FakeTcpDialer(), new FakeTlsProvider(), time, connectTimeout: OneSecond), Direct);

        Assert.AreEqual(ConnectPhase.ResolvingNameOverHttps, phase);
    }

    [TestMethod]
    public async Task ConnectAsync_StallingDialAfterTheResolve_LeavesThePhaseAtDialling()
    {
        var time = new ManualTimeProvider();
        var dialer = new StallingTcpDialer { OnStalled = () => time.Advance(1000) };

        var phase = await PhaseAtTheLimitAsync(new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, new FakeTlsProvider(), time, connectTimeout: OneSecond), Direct);

        Assert.AreEqual(ConnectPhase.Dialling, phase);
    }

    [TestMethod]
    public async Task ConnectAsync_StallingTlsHandshake_LeavesThePhaseAtHandshakingOverTcp()
    {
        var time = new ManualTimeProvider();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new FakeConnection() };
        var tls = new StallingTlsProvider { OnStalled = () => time.Advance(1000) };

        var phase = await PhaseAtTheLimitAsync(new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, tls, time, connectTimeout: OneSecond), Direct);

        Assert.AreEqual(ConnectPhase.HandshakingOverTcp, phase);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http, ConnectPhase.AwaitingConnectReply)]
    [DataRow(ProxyKind.Socks5Hostname, ConnectPhase.HandshakingOverTcp)]
    public async Task ConnectAsync_SilentProxy_LeavesThePhaseAtWhatTheProxyOwes(ProxyKind kind, ConnectPhase expected)
    {
        var time = new ManualTimeProvider();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new StallingConnection { OnStalled = () => time.Advance(1000) } };

        var phase = await PhaseAtTheLimitAsync(new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, new FakeTlsProvider(), time, connectTimeout: OneSecond), Through(kind));

        Assert.AreEqual(expected, phase);
    }

    [TestMethod]
    public async Task ConnectAsync_ProxyRefusedTheConnect_NoLongerAwaitsTheReply()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 407 No\r\nProxy-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n"));
        ConnectPhaseProgress progress = new();
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), new FakeTcpDialer { DialOutcome = _ => connection }, new FakeTlsProvider(), new ManualTimeProvider());

        var result = await connector.ConnectAsync(Through(ProxyKind.Http) with { PhaseProgress = progress }, CancellationToken.None);

        Assert.IsNull(result.Connection);
        Assert.AreEqual(ConnectPhase.HandshakingOverTcp, progress.Phase);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "--connect-timeout")]
    [DataRow(true, DisplayName = "-m")]
    public async Task ConnectAsync_HttpsProxyNeverAnswersItsClientHello_FailsWithTheTimedOutAfterMillisecondsText(bool isMaxTime)
    {
        // curl 8.24.0 (Schannel) --connect-timeout 1 -x https://127.0.0.1:<port> https://example.test/ against a listener that
        // never answers: curl: (28) Connection timed out after 1006 milliseconds, as with -m 1.
        var time = new ManualTimeProvider();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new FakeConnection() };
        var proxyTls = new StallingTlsProvider { OnStalled = () => time.Advance(1000) };
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, new FakeTlsProvider(), time, proxyTlsProvider: proxyTls, connectTimeout: OneSecond) { IsConnectLimitMaxTime = isMaxTime };
        ConnectPhaseProgress progress = new();

        var result = await connector.ConnectAsync(Through(ProxyKind.Https) with { PhaseProgress = progress }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1000 milliseconds", result.ErrorMessage);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
        Assert.AreEqual(ConnectPhase.HandshakingOverTcp, progress.Phase);
    }

    private static ConnectTarget Through(ProxyKind kind) => Direct with { Proxy = new ProxyEndpoint(kind, "proxy.example", 1080, null) };

    private static async Task<ConnectPhase> PhaseAtTheLimitAsync(TcpConnector connector, ConnectTarget target)
    {
        ConnectPhaseProgress progress = new();

        var result = await connector.ConnectAsync(target with { PhaseProgress = progress }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        return progress.Phase;
    }

    /// <summary>A connector whose connect ends only when its token is cancelled.</summary>
    private sealed class NeverAnsweringConnector(Action onStalled) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            onStalled();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}

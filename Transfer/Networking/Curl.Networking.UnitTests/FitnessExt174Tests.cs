using System.Net;
using System.Text;

using Curl.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// EXT-174 (BL-6531): <c>--proxy-digest</c> and <c>--proxy-anyauth</c> answer the <c>407</c> a proxy sends to a CONNECT-UDP
/// request as they answer one to a CONNECT: a second request with <c>Proxy-Authorization: Digest</c>, on the same
/// connection when the reply leaves it reusable and on a new one when the proxy closes it.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private const string UdpDigestChallengeKeepingAlive =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"n\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";

    private const string UdpDigestChallengeClosing =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"n\", qop=\"auth\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private const string UdpStaleDigestChallengeClosing =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"n\", qop=\"auth\", stale=true\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private static readonly ProxyEndpoint DigestUdpProxy = new(ProxyKind.Http, "proxy.example", 3128, new NetworkCredential("u", "p"));

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest)]
    [DataRow(HttpAuthSchemes.Any)]
    public async Task OpenUdpTunnelAsync_WhenTheProxyChallengesWithDigest_AnswersOnANewConnectionTheProxyClosed(HttpAuthSchemes schemes)
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeClosing));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(UpgradeReply));
        var (connector, dialer) = DigestTunnelConnector(schemes, first, second);
        Diagnostics.Arrange("proxy", "407 Digest, connection closed, then 101");

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(2, dialer.DialedEndPoints);
        Assert.IsFalse(WrittenText(first).Contains("Proxy-Authorization", StringComparison.Ordinal));
        StringAssert.Contains(WrittenText(second), "Proxy-Authorization: Digest username=\"u\", realm=\"r\", nonce=\"n\"");
        Assert.IsTrue(first.IsDisposed);
        Assert.IsNotNull(result.Channel);
        await result.Channel.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyChallengesWithDigestAndKeepsTheConnection_AnswersOnThatConnection()
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeKeepingAlive + UpgradeReply));
        var (connector, dialer) = DigestTunnelConnector(HttpAuthSchemes.Digest, only);
        Diagnostics.Arrange("proxy", "407 Digest keeping the connection, then 101 on it");

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, dialer.DialedEndPoints);
        Assert.AreEqual(2, WrittenText(only).Split("GET http://proxy.example:3128/.well-known/masque/udp/coap.test/5683/").Length - 1);
        StringAssert.Contains(WrittenText(only), "Proxy-Authorization: Digest");
        Assert.IsNotNull(result.Channel);
        await result.Channel.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheDigestAnswerIsRefusedToo_FailsWithExit7AfterTwoRequests()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeClosing));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeClosing));
        var (connector, dialer) = DigestTunnelConnector(HttpAuthSchemes.Digest, first, second);

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT-UDP tunnel failed, response 407", result.ErrorMessage);
        Assert.HasCount(2, dialer.DialedEndPoints);
        Assert.IsNull(result.Channel);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenOnlyBasicIsAllowedAndTheProxyOffersDigest_FailsWithExit7AfterOneRequest()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeClosing));
        var (connector, dialer) = DigestTunnelConnector(HttpAuthSchemes.Basic, first);

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.HasCount(1, dialer.DialedEndPoints);
        StringAssert.Contains(WrittenText(first), "Proxy-Authorization: Basic dTpw");
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenEveryAnswerMeetsAStaleNonce_GivesUpAfterTheReconnectLimit()
    {
        var connections = Enumerable.Range(0, 8).Select(_ => new ScriptedConnection(Encoding.Latin1.GetBytes(UdpStaleDigestChallengeClosing))).ToArray();
        var (connector, dialer) = DigestTunnelConnector(HttpAuthSchemes.Digest, connections);

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Could not connect to server", result.ErrorMessage);
        Assert.HasCount(6, dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheAuthenticatorFailsAnsweringTheChallenge_FailsWithItsExitCodeAndMessage()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(UdpDigestChallengeClosing));
        var queue = new Queue<ScriptedConnection>([first]);
        var options = HttpProxyTunnelOptions.Default with { ProxyAuthSchemes = HttpAuthSchemes.Digest, ProxyAuthenticator = new FailingOnChallengeAuthenticator() };
        var connector = new TcpConnector(new FakeDnsResolver(TunnelProxyAddress), new FakeTcpDialer { DialOutcome = _ => queue.Dequeue() }, new FakeTlsProvider(), new ManualTimeProvider(), options);

        var result = await connector.OpenUdpTunnelAsync(DigestUdpTarget(), CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.AuthError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        Assert.AreEqual("cannot answer", result.ErrorMessage);
        Assert.IsTrue(first.IsDisposed);
    }

    private sealed class FailingOnChallengeAuthenticator : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            challenges.Count == 0 ? "Basic dTpw" : throw new HttpAuthenticationFailedException(CurlExitCode.AuthError, "cannot answer");
    }

    private static ConnectTarget DigestUdpTarget() =>
        new("coap.test", 5683, UseTls: false) { Proxy = DigestUdpProxy };

    private static string WrittenText(ScriptedConnection connection) => Encoding.Latin1.GetString([.. connection.Written]);

    private static (TcpConnector Connector, FakeTcpDialer Dialer) DigestTunnelConnector(HttpAuthSchemes schemes, params ScriptedConnection[] connections)
    {
        var queue = new Queue<ScriptedConnection>(connections);
        var dialer = new FakeTcpDialer { DialOutcome = _ => queue.Dequeue() };
        var options = HttpProxyTunnelOptions.Default with
        {
            ProxyAuthSchemes = schemes,
            ProxyAuthenticator = new RankedHttpAuthenticator(
                new BasicAndBearerAuthenticator(Encoding.UTF8),
                new DigestAuthenticator(Encoding.UTF8, () => "0123456789abcdef"),
                new NegotiateHttpAuthenticator(new SystemSecurityContextFactory()),
                new NtlmHttpAuthenticator(new SystemSecurityContextFactory(), matchesSspiBuild: false)),
        };
        var connector = new TcpConnector(new FakeDnsResolver(TunnelProxyAddress), dialer, new FakeTlsProvider(), new ManualTimeProvider(), options);
        return (connector, dialer);
    }
}

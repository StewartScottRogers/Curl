using System.Net;
using System.Net.Sockets;
using System.Text;

using Curl.Authentication;
using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins the proxy CONNECT and SOCKS failure texts, resends and timeouts curl 8.24.0 has (measured against its
/// official Windows build on 2026-12-23; STD-554, STD-555, STD-558, STD-562, STD-563).
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string DigestRefusal = "HTTP/1.1 407 No\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"n\", qop=\"auth\"\r\n";

    [TestMethod]
    public async Task ConnectAsync_WithProxyDigest_WhenThe407BodyIsCutShort_FailsWithProxyConnectAbortedAndConnectsOnce()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestRefusal + "Content-Length: 100\r\n\r\nabc"));
        var (connector, dialer) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, connection, new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
        Assert.HasCount(1, dialer.DialedEndPoints);
    }

    [TestMethod]
    [DataRow("Content-Length: 0\r\n", true)]
    [DataRow("Content-Length: 4\r\n", true, DisplayName = "a body with a length")]
    [DataRow("", false, DisplayName = "no body length")]
    public async Task ConnectAsync_WithProxyDigest_WhenTheSecondConnectIsReset_WordsItByWhetherTheRefusalHadABodyLength(string lengthLine, bool isReceiveFailure)
    {
        var body = lengthLine.EndsWith("4\r\n", StringComparison.Ordinal) ? "deny" : string.Empty;
        var reset = new IOException("Unable to read data from the transport connection.", new SocketException((int)SocketError.ConnectionReset));
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestRefusal + lengthLine + "\r\n" + body)) { ExceptionAfterScript = reset };
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, connection);
        string? expected = isReceiveFailure ? CurlSocketErrorText.ReceiveFailure(reset) : "Proxy CONNECT aborted";

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http, false, "Proxy CONNECT aborted due to timeout", DisplayName = "--connect-timeout on an HTTP proxy")]
    [DataRow(ProxyKind.Http, true, "Connection timed out after 2000 milliseconds", DisplayName = "-m on an HTTP proxy")]
    [DataRow(ProxyKind.Socks4, false, "Connection timed out after 2000 milliseconds", DisplayName = "--connect-timeout on SOCKS4")]
    [DataRow(ProxyKind.Socks5Hostname, false, "Connection timed out after 2000 milliseconds", DisplayName = "--connect-timeout on SOCKS5")]
    public async Task ConnectAsync_WhenASilentProxyOutlastsTheConnectLimit_SaysWhatCurlSays(ProxyKind kind, bool isMaxTime, string expected)
    {
        var time = new ManualTimeProvider();
        var events = new RecordingTransferEvents();
        var connection = new StallingConnection { OnStalled = () => time.Advance(2000) };
        var dialer = new FakeTcpDialer { DialOutcome = _ => connection };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider(), time, connectTimeout: OneSecond) { IsConnectLimitMaxTime = isMaxTime };
        var target = new ConnectTarget("127.0.0.1", 80, UseTls: false) { Events = events, Proxy = new ProxyEndpoint(kind, "proxy.example", 1080, null) };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
        Assert.AreEqual(expected, events.Info[^1]);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    [DataRow(new byte[] { 5, 0, 0, 9, 1, 2 }, "Failed to receive SOCKS response, proxy closed connection", DisplayName = "a short reply of unknown type")]
    [DataRow(new byte[] { 5, 5, 0, 1, 0, 0 }, "Failed to receive SOCKS response, proxy closed connection", DisplayName = "a short refusal")]
    [DataRow(new byte[] { 5, 0, 0, 9, 1, 2, 3, 4, 0, 80 }, "SOCKS5 reply has wrong address type.", DisplayName = "ten bytes of unknown type")]
    [DataRow(new byte[] { 4, 0, 0, 1, 0, 0, 0, 0, 0, 0 }, "SOCKS5 reply has version 4, version should be 5.", DisplayName = "version 4")]
    public async Task ConnectAsync_WithAnUnreadableSocks5Reply_SaysWhyThenThatItCannotComplete(byte[] reply, string expected)
    {
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection([5, 0, .. reply]);
        var dialer = new FakeTcpDialer { DialOutcome = _ => connection };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider(), new ManualTimeProvider());
        var target = new ConnectTarget("h.example", 80, UseTls: false) { Events = events, Proxy = new ProxyEndpoint(ProxyKind.Socks5Hostname, "proxy.example", 1080, null) };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
        CollectionAssert.IsSubsetOf(new[] { expected, "cannot complete SOCKS5 connection to h.example. (0)" }, events.Info);
    }

    [TestMethod]
    [DataRow("algorithm=SHA-256, nonce=\"n\"", "SEC_E_QOP_NOT_SUPPORTED")]
    [DataRow("qop=\"auth\"", "SEC_E_INVALID_TOKEN", DisplayName = "no nonce")]
    public async Task ConnectAsync_WithProxyDigest_WhenSspiRefusesTheChallenge_SaysTheConnectCouldNotBeSent(string parameters, string status)
    {
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "HTTP/1.1 407 No\r\nProxy-Authenticate: Digest realm=\"r\", " + parameters + "\r\nContent-Length: 0\r\n\r\n"));
        var dialer = new FakeTcpDialer { DialOutcome = _ => connection };
        var authenticator = new DigestAuthenticator(Encoding.UTF8, () => "c", matchesSspiBuild: true);
        var connector = new TcpConnector(
            new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider(), new ManualTimeProvider(),
            HttpProxyTunnelOptions.Default with { ProxyAuthenticator = authenticator, ProxyAuthSchemes = HttpAuthSchemes.Digest });

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        Assert.AreEqual("Failed sending CONNECT to proxy", result.ErrorMessage);
        Assert.Contains(line => line.StartsWith("schannel: InitializeSecurityContext failed: " + status, StringComparison.Ordinal), events.Info);
        Assert.Contains("Failed sending CONNECT to proxy", events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyAnyAuth_WhenNegotiateMakesNoToken_SendsTheConnectAgainWithoutProxyAuthorization()
    {
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "HTTP/1.1 407 No\r\nProxy-Authenticate: Negotiate\r\nContent-Length: 0\r\n\r\n" + EstablishedReply));
        var tokens = new ScriptedTokenSource(new SecurityContextStep(SecurityContextStatus.NoCredentials, []));
        var (connector, dialer) = CreateTokenConnector(HttpAuthSchemes.Any, tokens, matchesSspiBuild: false, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(UnauthenticatedConnect + UnauthenticatedConnect, Encoding.Latin1.GetString([.. connection.Written]));
        Assert.HasCount(1, dialer.DialedEndPoints);
        Assert.Contains($"Proxy auth using Negotiate with user '{AuthenticatingProxy.Credential!.UserName}'", events.Info);
    }
}

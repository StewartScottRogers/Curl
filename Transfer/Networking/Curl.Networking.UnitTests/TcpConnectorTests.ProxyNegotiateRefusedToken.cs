using System.Net;
using System.Text;
using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins a CONNECT whose Negotiate token the proxy refuses (STD-527, BL-6998), as curlimages/curl
/// 8.24.0 shows it with <c>-v -p -x ... --proxy-negotiate -U :</c>: <c>Proxy auth using
/// Negotiate</c> before the CONNECT; after the <c>Proxy-Authenticate</c> line the context's own
/// failure line, if any, and <c>Negotiate failed after a token was sent, closing connection</c>; no
/// <c>Ignore N bytes of response-body</c>; and exit 7.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string NegotiateClosingLine = "* " + HttpNegotiateConnectionState.FailedAfterTokenLine;

    [TestMethod]
    [DataRow("Negotiate")]
    [DataRow("Basic realm=\"x\", Negotiate")]
    public async Task ConnectAsync_WithProxyNegotiate_WhenABareChallengeAnswersTheToken_WritesTheClosingLineAfterItAndIgnoresNoBody(string challenge)
    {
        var tokens = new ScriptedTokenSource(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));

        var (result, connection, events) = await ConnectWithRefusedNegotiateTokenAsync(tokens, challenge, fails: false);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(TokenConnect("Negotiate AQID"), Encoding.Latin1.GetString([.. connection.Written]));
        var picked = events.Transcript.IndexOf("* Proxy auth using Negotiate with user ''");
        Assert.IsGreaterThanOrEqualTo(0, picked);
        Assert.AreEqual("* Establishing HTTP proxy tunnel to example.test:80", events.Transcript[picked + 1]);
        var header = events.Transcript.IndexOf("< Proxy-Authenticate: " + challenge);
        Assert.AreEqual(NegotiateClosingLine, events.Transcript[header + 1]);
        Assert.AreEqual("< Content-Length: 4", events.Transcript[header + 2]);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Ignore ", StringComparison.Ordinal)));
        Assert.Contains("CONNECT tunnel failed, response 407", events.Info);
        Assert.AreEqual(1, tokens.ContextsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNegotiate_WhenTheMechanismIsRejected_WritesTheContextsLineThenTheClosingLineAfterTheChallenge()
    {
        var tokens = new ScriptedTokenSource(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));

        var (result, _, events) = await ConnectWithRefusedNegotiateTokenAsync(tokens, "Negotiate oQcwBaADCgEC", fails: false);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        var header = events.Transcript.IndexOf("< Proxy-Authenticate: Negotiate oQcwBaADCgEC");
        StringAssert.StartsWith(events.Transcript[header + 1], "* InitializeSecurityContext failed: ");
        Assert.AreEqual(NegotiateClosingLine, events.Transcript[header + 2]);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Ignore ", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNegotiateAndFail_WhenTheTokenIsRefused_WritesNoRefusalLine()
    {
        var tokens = new ScriptedTokenSource(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));

        var (result, _, events) = await ConnectWithRefusedNegotiateTokenAsync(tokens, "Negotiate", fails: true);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("HTTP response code said error", result.ErrorMessage);
        Assert.DoesNotContain("CONNECT tunnel failed, response 407", events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNegotiate_WhenTheRefusalOffersNoNegotiate_WritesNoClosingLine()
    {
        var tokens = new ScriptedTokenSource(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));

        var (result, _, events) = await ConnectWithRefusedNegotiateTokenAsync(tokens, "Basic realm=\"x\"", fails: false);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.DoesNotContain(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info);
        Assert.Contains("Ignore 4 bytes of response-body", events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNegotiate_WhenTheAuthenticatorFailsOnTheChallenge_FailsWithItsExitCodeAndMessage()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Negotiate YII\r\nContent-Length: 4\r\n\r\ndeny"));
        var options = HttpProxyTunnelOptions.Default with { ProxyAuthSchemes = HttpAuthSchemes.Negotiate, ProxyAuthenticator = new FailingOnNegotiateChallengeAuthenticator() };
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), new FakeTcpDialer { DialOutcome = _ => connection }, new FakeTlsProvider(), new ManualTimeProvider(), options);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.AuthError, result.ExitCode);
        Assert.AreEqual("cannot go on", result.ErrorMessage);
        Assert.IsTrue(connection.IsDisposed);
    }

    private sealed class FailingOnNegotiateChallengeAuthenticator : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) => "Negotiate AQID";

        public ValueTask<string?> ContinueAuthorizationAsync(HttpAuthRequest request, string sentAuthorization, bool sentBeforeAnyChallenge, IReadOnlyList<string> challenges, CancellationToken cancellationToken) =>
            throw new HttpAuthenticationFailedException(CurlExitCode.AuthError, "cannot go on");
    }

    [TestMethod]
    public void ReportBeforeConnect_ForNegotiateAloneWithAUserAndNoToken_NamesNegotiate()
    {
        var events = new RecordingTransferEvents();
        var request = new HttpAuthRequest("CONNECT", CurlUrl.Parse("http://127.0.0.1:18602/"), "example.test:80", new NetworkCredential("bob", "x"), null, HttpAuthSchemes.Negotiate, IsProxy: true);

        ConnectTunnelVerboseLines.ReportBeforeConnect(events, request, null, answersChallenge: false);

        Assert.AreEqual("* Proxy auth using Negotiate with user 'bob'", events.Transcript[0]);
    }

    // A proxy answering 407 with challenge to the CONNECT that carries the context's first token.
    private async Task<(ConnectResult Result, ScriptedConnection Connection, RecordingTransferEvents Events)> ConnectWithRefusedNegotiateTokenAsync(
        ScriptedTokenSource tokens,
        string challenge,
        bool fails)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(
            "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: " + challenge + "\r\nContent-Length: 4\r\n\r\ndeny"));
        var (connector, _) = CreateTokenConnector(HttpAuthSchemes.Negotiate, tokens, matchesSspiBuild: false, connection);
        var events = new RecordingTransferEvents();
        var proxy = AuthenticatingProxy with { Credential = new NetworkCredential(string.Empty, string.Empty) };

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Proxy = proxy, Events = events, FailsOnHttpErrorStatus = fails });
        return (result, connection, events);
    }
}

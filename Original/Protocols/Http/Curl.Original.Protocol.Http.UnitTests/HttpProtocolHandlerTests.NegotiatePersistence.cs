using System.Net;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins the Negotiate state a connection keeps across its requests, as curl 8.23.0's
/// <c>Curl_output_negotiate</c> keeps it on the connection (BL-6730, ADR-1628): a request on a
/// connection whose exchange succeeded without persistent authentication writes curl's cleanup line
/// and sends a new token; one whose authentication persists sends no <c>Authorization</c>. Each
/// test runs one request per <see cref="HttpProtocolHandler.ExecuteAsync" />, as a followed
/// redirect or the next URL does, on connections that share one state, as a pooled connection's
/// leases do. The logic is platform-neutral, so these run everywhere.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string NegotiateCleanupInfo = "Curl_output_negotiate, no persistent authentication: cleanup existing context";

    private const string NegotiateServerAuthEmptyUser = "Server auth using Negotiate with user ''";

    private const string NegotiateMovedHead = "HTTP/1.1 301 Moved Permanently\r\nLocation: /b\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_NegotiateOnAConnectionWhoseTokenDrewA301_WritesCurlsCleanupLineBeforeServerAuthAndSendsANewToken()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        Diagnostics.Arrange("scripted responses", "301 on the first request, 200 on the second, one connection state");

        (RecordingTransferEvents first, _) = await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateMovedHead);
        Diagnostics.Assert("stage after the 301", HttpNegotiateStage.Succeeded, state.Stage);
        (RecordingTransferEvents second, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, OkHead + "ok");

        WriteEvents("first request's info lines", first.Info);
        WriteEvents("second request's info lines", second.Info);
        Diagnostics.Assert("cleanup lines on the first request", 0, first.Info.Count(line => line == NegotiateCleanupInfo));
        Assert.DoesNotContain(NegotiateCleanupInfo, first.Info);
        int serverAuth = second.Info.IndexOf(NegotiateServerAuthEmptyUser);
        Diagnostics.Assert("line before Server auth", NegotiateCleanupInfo, serverAuth > 0 ? second.Info[serverAuth - 1] : "(none)");
        Assert.AreEqual(NegotiateCleanupInfo, second.Info[serverAuth - 1]);
        Assert.AreEqual(1, second.Info.Count(line => line == NegotiateCleanupInfo));
        Diagnostics.Diff("second request written", OneLine(NegotiateRequest("BwgJ")), OneLine(written));
        Assert.AreEqual(NegotiateRequest("BwgJ"), written);
        Assert.AreEqual(HttpNegotiateStage.Succeeded, state.Stage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateOnAConnectionThatKeepsNoState_WritesNoCleanupLine()
    {
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        Diagnostics.Arrange("connections", "two without Negotiate state, as a new connection each");

        (RecordingTransferEvents first, _) = await NegotiateOnKeptConnectionAsync(state: null, tokens, NegotiateMovedHead);
        (RecordingTransferEvents second, string written) = await NegotiateOnKeptConnectionAsync(state: null, tokens, OkHead + "ok");

        WriteEvents("second request's info lines", second.Info);
        Diagnostics.Assert("cleanup lines", 0, first.Info.Concat(second.Info).Count(line => line == NegotiateCleanupInfo));
        Assert.DoesNotContain(NegotiateCleanupInfo, first.Info.Concat(second.Info).ToList());
        Assert.AreEqual(NegotiateRequest("BwgJ"), written);
    }

    [TestMethod]
    public async Task ExecuteAsync_PersistentAuthTrueOnThe200_WritesCurlsNoauthpersistLineAndSendsNoAuthorizationNext()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        const string PersistentOk = "HTTP/1.1 200 OK\r\nPersistent-Auth: true\r\nContent-Length: 2\r\n\r\nok";
        Diagnostics.Arrange("scripted responses", "200 with Persistent-Auth: true, then 200");

        (RecordingTransferEvents first, _) = await NegotiateOnKeptConnectionAsync(state, tokens, PersistentOk);
        (RecordingTransferEvents second, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, OkHead + "ok");

        WriteEvents("first request's events", first.Events);
        int header = first.Events.IndexOf("< Persistent-Auth: true\r\n");
        Diagnostics.Assert("line before the header", "* Negotiate: noauthpersist -> 0, header part: true", header > 0 ? first.Events[header - 1] : "(none)");
        Assert.AreEqual("* Negotiate: noauthpersist -> 0, header part: true", first.Events[header - 1]);
        Diagnostics.Diff("second request written", OneLine(NoAuthorizationRequest), OneLine(written));
        Assert.AreEqual(NoAuthorizationRequest, written);
        Assert.Contains(NegotiateServerAuthEmptyUser, second.Info);
        Assert.DoesNotContain(NegotiateCleanupInfo, second.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_PersistentAuthFalseOnThe200_WritesNoauthpersist1AndCleansUpNext()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        const string NotPersistentOk = "HTTP/1.1 200 OK\r\npersistent-auth: False\r\nContent-Length: 2\r\n\r\nok";
        Diagnostics.Arrange("scripted responses", "200 with persistent-auth: False, then 200");

        (RecordingTransferEvents first, _) = await NegotiateOnKeptConnectionAsync(state, tokens, NotPersistentOk);
        (RecordingTransferEvents second, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, OkHead + "ok");

        WriteEvents("first request's info lines", first.Info);
        Assert.Contains("Negotiate: noauthpersist -> 1, header part: False", first.Info);
        Assert.Contains(NegotiateCleanupInfo, second.Info);
        Assert.AreEqual(NegotiateRequest("BwgJ"), written);
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateAfterAChallengeTokenWasAnswered_SendsNoAuthorizationOnTheNextRequest()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.Completed, [7, 8, 9]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [10, 11, 12]));
        Diagnostics.Arrange("scripted responses", "401 Negotiate BAUG then 200 on one request; 200 on the next");

        await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateChallengeHead("BAUG") + "nope", OkHead + "ok");
        Diagnostics.Assert("more than one request", true, state.HasMultipleRequests);
        (RecordingTransferEvents second, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, OkHead + "ok");

        Diagnostics.Diff("next request written", OneLine(NoAuthorizationRequest), OneLine(written));
        Assert.AreEqual(NoAuthorizationRequest, written);
        Assert.IsTrue(state.HasMultipleRequests);
        Assert.DoesNotContain(NegotiateCleanupInfo, second.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_BareNegotiateChallengeAfterASuccess_WritesCurlsAuthRestartedLine()
    {
        HttpNegotiateConnectionState state = new() { Stage = HttpNegotiateStage.Succeeded, HasMultipleRequests = true };
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        Diagnostics.Arrange("connection state", "Succeeded with persistent authentication");
        Diagnostics.Arrange("scripted responses", "401 Negotiate without a token, then 200");

        (RecordingTransferEvents events, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateChallengeHead(string.Empty) + "nope", OkHead + "ok");

        WriteEvents("events", events.Events);
        int challenge = events.Events.IndexOf("< WWW-Authenticate: Negotiate \r\n");
        Diagnostics.Assert("line before the challenge", "* Negotiate auth restarted", challenge > 0 ? events.Events[challenge - 1] : "(none)");
        Assert.AreEqual("* Negotiate auth restarted", events.Events[challenge - 1]);
        Diagnostics.Diff("requests written", OneLine(NoAuthorizationRequest + NegotiateRequest("BwgJ")), OneLine(written));
        Assert.AreEqual(NoAuthorizationRequest + NegotiateRequest("BwgJ"), written);
        Assert.AreEqual(HttpNegotiateStage.Succeeded, state.Stage);
        Assert.IsFalse(state.HasMultipleRequests);
    }

    [TestMethod]
    public async Task ExecuteAsync_BareNegotiateChallengeToASentToken_StartsTheConnectionOver()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));
        Diagnostics.Arrange("scripted response", "401 Negotiate without a token to the first token");

        (RecordingTransferEvents events, _) = await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateChallengeHead(string.Empty) + "nope");

        Diagnostics.Assert("stage", HttpNegotiateStage.None, state.Stage);
        Assert.AreEqual(HttpNegotiateStage.None, state.Stage);
        Assert.DoesNotContain("Negotiate auth restarted", events.Info);
    }

    // curl 8.24.0's http_auth_nego_fail: a bare challenge after a token was sent says so and closes the connection.
    [TestMethod]
    public async Task ExecuteAsync_BareNegotiateChallengeToASentToken_WritesTheClosingLineAndShutsTheConnectionDown()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));
        Diagnostics.Arrange("scripted response", "401 Negotiate without a token to the first token");

        (RecordingTransferEvents events, _) = await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateChallengeHead(string.Empty) + "nope");

        WriteEvents("events", events.Events);
        int challenge = events.Events.IndexOf("< WWW-Authenticate: Negotiate \r\n");
        Diagnostics.Assert("line before the challenge", "* " + HttpNegotiateConnectionState.FailedAfterTokenLine, challenge > 0 ? events.Events[challenge - 1] : "(none)");
        Assert.AreEqual("* " + HttpNegotiateConnectionState.FailedAfterTokenLine, events.Events[challenge - 1]);
        Assert.IsTrue(state.ClosesConnection);
        Assert.Contains("shutting down connection #0", events.Info);
        Assert.IsFalse(events.Info.Any(line => line.Contains("left intact", StringComparison.Ordinal)));
    }

    // STD-496: SPNEGO rejects the mechanism on the second leg (the Linux GSS-API build's words).
    [TestMethod]
    public async Task ExecuteAsync_SpnegoRejectsTheMechanismAfterAToken_WritesTheGssLinesAndShutsTheConnectionDownOnLinux()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));
        Diagnostics.Arrange("scripted response", "401 Negotiate oQcwBaADCgEC (an SPNEGO reject) to the first token");

        (RecordingTransferEvents events, _) = await NegotiateOnKeptConnectionAsync(state, tokens, wordsFailuresAsSspi: false, NegotiateChallengeHead("oQcwBaADCgEC") + "nope");

        WriteEvents("events", events.Events);
        int challenge = events.Events.IndexOf("< WWW-Authenticate: Negotiate oQcwBaADCgEC\r\n");
        string[] expected =
        [
            "* gss_init_sec_context() failed: An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism. ",
            "* " + HttpNegotiateConnectionState.FailedAfterTokenLine,
        ];
        Diagnostics.Assert("lines before the challenge", string.Join(" | ", expected), challenge > 1 ? string.Join(" | ", events.Events[(challenge - 2)..challenge]) : "(none)");
        CollectionAssert.AreEqual(expected, events.Events.GetRange(challenge - 2, 2));
        Assert.IsTrue(state.ClosesConnection);
        Assert.Contains("shutting down connection #0", events.Info);
        Assert.IsFalse(events.Info.Any(line => line.Contains("left intact", StringComparison.Ordinal)));
    }

    // The same failure on the Windows SSPI build: curl 8.24.0's http_auth_nego_fail closes the connection whatever the wording.
    [TestMethod]
    public async Task ExecuteAsync_ContextRefusesTheAcceptorsTokenAfterAToken_WritesTheSspiLineAndShutsTheConnectionDownOnWindows()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.Refused, []));
        Diagnostics.Arrange("scripted response", "401 Negotiate BAUG to the first token");

        (RecordingTransferEvents events, _) = await NegotiateOnKeptConnectionAsync(state, tokens, wordsFailuresAsSspi: true, NegotiateChallengeHead("BAUG") + "nope");

        WriteEvents("info lines", events.Info);
        Assert.Contains("InitializeSecurityContext failed: SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed", events.Info);
        Assert.Contains(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info);
        Assert.IsTrue(state.ClosesConnection);
        Assert.Contains("shutting down connection #0", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_ContextCompletesWithTheAcceptorsToken_LeavesTheConnectionIntact()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.Completed, [7, 8, 9]));
        Diagnostics.Arrange("scripted responses", "401 Negotiate BAUG then 200");

        (RecordingTransferEvents events, _) = await NegotiateOnKeptConnectionAsync(state, tokens, wordsFailuresAsSspi: false, NegotiateChallengeHead("BAUG") + "nope", OkHead + "ok");

        WriteEvents("info lines", events.Info);
        Assert.IsFalse(state.ClosesConnection);
        Assert.DoesNotContain(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info);
        Assert.IsTrue(events.Info.Any(line => line.Contains("left intact", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_BareNegotiateChallengeOnANewConnection_IsReceived()
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []), new SecurityContextStep(SecurityContextStatus.NoCredentials, []));
        Diagnostics.Arrange("scripted response", "401 Negotiate without a token; the context makes no token");

        await NegotiateOnKeptConnectionAsync(state, tokens, NegotiateChallengeHead(string.Empty) + "nope");

        Diagnostics.Assert("stage", HttpNegotiateStage.Received, state.Stage);
        Assert.AreEqual(HttpNegotiateStage.Received, state.Stage);
        Assert.IsFalse(state.HasNegotiateData);
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateContextMakesNoTokenAfterASuccess_CleansUpAndStartsTheConnectionOver()
    {
        HttpNegotiateConnectionState state = new() { Stage = HttpNegotiateStage.Succeeded };
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []), new SecurityContextStep(SecurityContextStatus.NoCredentials, []));
        Diagnostics.Arrange("connection state", "Succeeded without persistent authentication; the context makes no token");

        (RecordingTransferEvents events, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, OkHead + "ok");

        WriteEvents("info lines", events.Info);
        Assert.Contains(NegotiateCleanupInfo, events.Info);
        Assert.AreEqual(NoAuthorizationRequest, written);
        Diagnostics.Assert("stage", HttpNegotiateStage.None, state.Stage);
        Assert.AreEqual(HttpNegotiateStage.None, state.Stage);
    }

    [TestMethod]
    public async Task ExecuteAsync_BasicRequestOnAConnectionWithNegotiateState_LeavesTheStateAlone()
    {
        HttpNegotiateConnectionState state = new() { Stage = HttpNegotiateStage.Succeeded };
        TurnTakingConnection connection = new(65536, "HTTP/1.1 200 OK\r\nPersistent-Auth: true\r\nContent-Length: 2\r\n\r\nok");
        RecordingTransferEvents events = new();
        TransferContext context = new() { Url = CurlUrl.Parse(AuthUrl), Output = new MemoryStream(), Credentials = new NetworkCredential("u", "p"), Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Basic }, Events = events };
        Diagnostics.Arrange("auth scheme", "Basic, on a connection whose Negotiate exchange succeeded");

        await NegotiateHandler(QueueConnector.For(new NegotiateKeepingConnection(connection, state)), new ScriptedTokenSource()).ExecuteAsync(context);

        Diagnostics.Assert("stage", HttpNegotiateStage.Succeeded, state.Stage);
        Assert.AreEqual(HttpNegotiateStage.Succeeded, state.Stage);
        Assert.IsFalse(state.HasPersistentAuthHeader);
        Assert.DoesNotContain(NegotiateCleanupInfo, events.Info);
    }

    private const string NoAuthorizationRequest = "GET /a HTTP/1.1\r\nHost: 127.0.0.1:18183\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n\r\n";

    /// <summary>
    /// Sends one <c>--negotiate -u :</c> request to <see cref="AuthUrl" /> on a connection that
    /// answers with <paramref name="responses" /> and keeps <paramref name="state" />, and gives
    /// its events and the bytes written.
    /// </summary>
    private Task<(RecordingTransferEvents Events, string Written)> NegotiateOnKeptConnectionAsync(HttpNegotiateConnectionState? state, ScriptedTokenSource tokens, params string[] responses) =>
        NegotiateOnKeptConnectionAsync(state, tokens, wordsFailuresAsSspi: null, responses);

    /// <summary>Does what the overload without <paramref name="wordsFailuresAsSspi" /> does, with the failures worded as that platform's curl words them.</summary>
    private async Task<(RecordingTransferEvents Events, string Written)> NegotiateOnKeptConnectionAsync(HttpNegotiateConnectionState? state, ScriptedTokenSource tokens, bool? wordsFailuresAsSspi, params string[] responses)
    {
        TurnTakingConnection connection = new(65536, responses);
        RecordingTransferEvents events = new();
        TransferContext context = new() { Url = CurlUrl.Parse(AuthUrl), Output = new MemoryStream(), Credentials = new NetworkCredential(string.Empty, string.Empty), Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Negotiate }, Events = events };
        string written = string.Empty;
        NegotiateKeepingConnection kept = new(connection, state) { WrittenAtDispose = text => written = text };

        TransferResult result = await NegotiateHandler(QueueConnector.For(kept), tokens, wordsFailuresAsSspi).ExecuteAsync(context);

        WriteResult(result);
        return (events, written);
    }

    /// <summary>
    /// A connection that keeps <paramref name="state" /> as its <see cref="IConnection.NegotiateState" />,
    /// as a pooled connection does, and forwards everything else to <paramref name="inner" />.
    /// </summary>
    private sealed class NegotiateKeepingConnection(TurnTakingConnection inner, HttpNegotiateConnectionState? state) : IConnection
    {
        public Action<string> WrittenAtDispose { get; init; } = _ => { };

        public bool IsSecure => inner.IsSecure;

        public EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

        public HttpNegotiateConnectionState? NegotiateState => state;

        public HttpNegotiateConnectionState? ProxyNegotiateState { get; init; }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => inner.ReadAsync(buffer, cancellationToken);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync()
        {
            WrittenAtDispose(inner.Written);
            return inner.DisposeAsync();
        }
    }
}

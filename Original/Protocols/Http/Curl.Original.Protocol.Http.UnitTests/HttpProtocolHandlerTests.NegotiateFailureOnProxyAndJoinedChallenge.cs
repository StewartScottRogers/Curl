using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins curl 8.24.0's <c>http_auth_nego_fail</c> where the refusal is not a lone
/// <c>WWW-Authenticate: Negotiate</c> (STD-527, BL-6998): a <c>Negotiate</c> joined to other
/// challenges by commas, and a forward proxy's <c>407</c>. Measured with curlimages/curl 8.24.0
/// against a mock that answers every request 401 or 407: the closing line goes before the
/// challenge header, after the context's own failure line, and the connection is shut down.
/// The logic is platform-neutral, so these run everywhere.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ClosingAfterToken = "* " + HttpNegotiateConnectionState.FailedAfterTokenLine;

    [TestMethod]
    [DataRow("Basic realm=\"x\", Negotiate")]
    [DataRow("Negotiate, Basic realm=\"x\"")]
    public async Task ExecuteAsync_BareNegotiateJoinedByCommasToASentToken_ClosesTheConnectionAndDoesNotRetry(string challenge)
    {
        HttpNegotiateConnectionState state = new();
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));
        Diagnostics.Arrange("challenge", challenge);
        string head = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: " + challenge + "\r\nContent-Length: 4\r\n\r\n";

        (RecordingTransferEvents events, string written) = await NegotiateOnKeptConnectionAsync(state, tokens, head + "nope");

        WriteEvents("events", events.Events);
        int header = events.Events.IndexOf("< WWW-Authenticate: " + challenge + "\r\n");
        Diagnostics.Assert("line before the challenge", ClosingAfterToken, header > 0 ? events.Events[header - 1] : "(none)");
        Assert.AreEqual(ClosingAfterToken, events.Events[header - 1]);
        Diagnostics.Diff("one request written", OneLine(NegotiateRequest("AQID")), OneLine(written));
        Assert.AreEqual(NegotiateRequest("AQID"), written);
        Assert.IsTrue(state.ClosesConnection);
        Assert.Contains("shutting down connection #0", events.Info);
    }

    [TestMethod]
    [DataRow("Negotiate")]
    [DataRow("Basic realm=\"x\", Negotiate")]
    public async Task ExecuteAsync_ProxyRefusesASentNegotiateTokenWithABareChallenge_ClosesTheConnection(string challenge)
    {
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));
        Diagnostics.Arrange("proxy challenge", challenge);

        (RecordingTransferEvents events, TransferResult result, string written) = await ProxyNegotiateRefusedAsync(tokens, challenge, proxyHeaders: []);

        int header = events.Events.IndexOf("< Proxy-Authenticate: " + challenge + "\r\n");
        Diagnostics.Assert("line before the challenge", ClosingAfterToken, header > 0 ? events.Events[header - 1] : "(none)");
        Assert.AreEqual(ClosingAfterToken, events.Events[header - 1]);
        Assert.AreEqual(407, result.Report!.ResponseCode);
        Assert.Contains("Proxy-Authorization: Negotiate AQID\r\n", written);
        Assert.Contains("shutting down connection #0", events.Info);
        Assert.IsFalse(events.Info.Any(line => line.Contains("left intact", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyAnswersASentNegotiateTokenWithARejectedMechanism_WritesTheGssLineThenClosesBeforeTheChallenge()
    {
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));
        Diagnostics.Arrange("proxy challenge", "Negotiate oQcwBaADCgEC");

        (RecordingTransferEvents events, _, _) = await ProxyNegotiateRefusedAsync(tokens, "Negotiate oQcwBaADCgEC", proxyHeaders: []);

        int header = events.Events.IndexOf("< Proxy-Authenticate: Negotiate oQcwBaADCgEC\r\n");
        Assert.IsGreaterThan(1, header);
        Assert.AreEqual(ClosingAfterToken, events.Events[header - 1]);
        StringAssert.StartsWith(events.Events[header - 2], "* InitializeSecurityContext failed: ");
        Assert.Contains("shutting down connection #0", events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyHeaderReplacesTheNegotiateValue_ABareChallengeLeavesTheConnectionIntact()
    {
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));
        Diagnostics.Arrange("proxy header", "Proxy-Authorization: x, so no token is sent");

        (RecordingTransferEvents events, _, _) = await ProxyNegotiateRefusedAsync(tokens, "Negotiate", proxyHeaders: ["Proxy-Authorization: x"]);

        Assert.DoesNotContain(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info);
        Assert.IsTrue(events.Info.Any(line => line.Contains("left intact", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Sends <c>--proxy-negotiate -U :</c> through a proxy that answers 407 with <paramref name="challenge" />.
    /// </summary>
    private async Task<(RecordingTransferEvents Events, TransferResult Result, string Written)> ProxyNegotiateRefusedAsync(
        ScriptedTokenSource tokens, string challenge, string[] proxyHeaders)
    {
        TurnTakingConnection connection = new(65536, "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: " + challenge + "\r\nContent-Length: 4\r\n\r\ndeny");
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(ProxyAuthUrl),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions
            {
                ForwardProxy = ChallengingProxy with { Credential = new NetworkCredential(string.Empty, string.Empty) },
                ProxyHeaders = proxyHeaders,
            },
        };

        TransferResult result = await ProxyTokenHandler(QueueConnector.For(connection), tokens, HttpAuthSchemes.Negotiate).ExecuteAsync(context);

        WriteResult(result);
        WriteEvents("events", events.Events);
        return (events, result, connection.Written);
    }
}

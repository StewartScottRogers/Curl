using System.Net;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins the forward proxy's Negotiate state across a connection's requests (BL-7104): curl 8.24.0, measured with two
/// URLs through a proxy that answers 200, writes its cleanup line before <c>Proxy auth using Negotiate</c> on the
/// second and sends a new token.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ProxyNegotiateAuthLine = "Proxy auth using Negotiate with user ''";

    [TestMethod]
    [DataRow("")]
    [DataRow("Persistent-Auth: true\r\n")]
    public async Task ExecuteAsync_SecondRequestThroughAnAcceptingNegotiateProxy_CleansUpAndSendsANewToken(string persistentAuth)
    {
        HttpNegotiateConnectionState proxyState = new();
        ScriptedTokenSource tokens = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7, 8, 9]));
        string ok = $"HTTP/1.1 200 OK\r\n{persistentAuth}Content-Length: 2\r\n\r\nok";

        (RecordingTransferEvents first, _) = await ThroughNegotiateProxyAsync(proxyState, tokens, ok);
        (RecordingTransferEvents second, string written) = await ThroughNegotiateProxyAsync(proxyState, tokens, ok);

        WriteEvents("second request's info lines", second.Info);
        Assert.DoesNotContain(NegotiateCleanupInfo, first.Info);
        int proxyAuth = second.Info.IndexOf(ProxyNegotiateAuthLine);
        Assert.AreEqual(NegotiateCleanupInfo, second.Info[proxyAuth - 1]);
        Assert.Contains("Proxy-Authorization: Negotiate BwgJ\r\n", written);
        Assert.AreEqual(HttpNegotiateStage.Succeeded, proxyState.Stage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateProxyThatAnswers407_LeavesNoContextToCleanUp()
    {
        HttpNegotiateConnectionState proxyState = new();
        ScriptedTokenSource tokens = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]));

        await ThroughNegotiateProxyAsync(proxyState, tokens, "HTTP/1.1 407 Auth\r\nContent-Length: 0\r\n\r\n");

        Assert.AreEqual(HttpNegotiateStage.None, proxyState.Stage);
    }

    private async Task<(RecordingTransferEvents Events, string Written)> ThroughNegotiateProxyAsync(HttpNegotiateConnectionState proxyState, ScriptedTokenSource tokens, string response)
    {
        TurnTakingConnection connection = new(65536, [response]);
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(ProxyAuthUrl),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { ForwardProxy = ChallengingProxy with { Credential = new NetworkCredential(string.Empty, string.Empty) } },
            Events = events,
        };
        string written = string.Empty;
        NegotiateKeepingConnection kept = new(connection, null) { ProxyNegotiateState = proxyState, WrittenAtDispose = text => written = text };

        WriteResult(await ProxyTokenHandler(QueueConnector.For(kept), tokens, HttpAuthSchemes.Negotiate).ExecuteAsync(context));

        return (events, written);
    }
}

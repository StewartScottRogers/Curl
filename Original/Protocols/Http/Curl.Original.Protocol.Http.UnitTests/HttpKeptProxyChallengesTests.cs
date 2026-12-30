using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins to whom a proxy's kept, unanswered challenges are answered: the first request through the proxy that made them, at
/// its own host and port, and no other proxy and no server (BL-7622).
/// </summary>
[TestClass]
public sealed class HttpKeptProxyChallengesTests
{
    [TestMethod]
    [DataRow("Proxy", 8080, true)]
    [DataRow("other", 8080, false)]
    [DataRow("proxy", 8081, false)]
    [DataRow(null, 0, false)]
    public async Task ExecuteAsync_KeptProxyChallenges_AreAnsweredToThatProxyAlone(string? host, int port, bool answered)
    {
        TurnTakingConnection connection = new(65536, "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions
            {
                ForwardProxy = host is null ? null : new ProxyEndpoint(ProxyKind.Http, host, port, new NetworkCredential("u", "p")),
                KeptProxyChallenges = new UnansweredProxyChallenges("proxy", 8080, ["Basic realm=\"r\""]),
            },
        };

        await new HttpProtocolHandler(QueueConnector.For(connection), new ScriptedAuthenticator(null, "Basic dTpw")).ExecuteAsync(context);

        Assert.AreEqual(answered, connection.Written.Contains("Proxy-Authorization: Basic dTpw", StringComparison.Ordinal), connection.Written);
        Assert.DoesNotContain("\nAuthorization:", connection.Written);
    }

    [TestMethod]
    [DataRow("NTLM TlRMTVNTUAAC", "NTLM")]
    [DataRow("negotiate oRQwEg==", "negotiate")]
    [DataRow("Digest realm=\"r\", nonce=\"n\"", "Digest realm=\"r\", nonce=\"n\"")]
    public async Task ExecuteAsync_ReconnectFailsAfterAProxyChallenge_KeepsNoTokenOfTheClosedConnection(string challenge, string kept)
    {
        ConnectResult first = ConnectResult.Connected(
            new TurnTakingConnection(65536, $"HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: {challenge}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"), null);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, new NetworkCredential("u", "p")) },
        };

        TransferResult result = await new HttpProtocolHandler(
            new QueueConnector(first, ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused")),
            new ScriptedAuthenticator(null, "Basic dTpw")).ExecuteAsync(context);

        Assert.AreEqual(kept, result.Report!.ProxyChallengesLeftUnanswered!.Challenges.Single());
    }
}

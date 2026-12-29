using System.Net;
using System.Text;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what follows a 401 to a request that sent a Basic or Digest answer under <c>--anyauth</c>, as measured
/// with curl 8.24.0 on Windows and Linux (BL-7518), and the same for a forward proxy's 407 under
/// <c>--proxy-anyauth</c> (BL-7542).
/// </summary>
[TestClass]
public sealed class HttpOtherSchemeChallengeTests
{
    private const string Basic = "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n";
    private const string Digest = "HTTP/1.1 401 X\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"n1\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";
    private const string StaleDigest = "HTTP/1.1 401 X\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"n2\", qop=\"auth\", stale=true\r\nContent-Length: 0\r\n\r\n";
    private const string Both = "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"n1\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";
    private const string Ok = "HTTP/1.1 200 X\r\nContent-Length: 0\r\n\r\n";
    private const string DigestProblem = "Digest authentication problem, ignoring.";

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest, new[] { Basic, Ok }, 200, 0, DisplayName = "Digest picked by an earlier hop to another host, then Basic")]
    [DataRow(HttpAuthSchemes.None, new[] { Basic, Digest, Ok }, 200, 0, DisplayName = "Basic, then Digest")]
    [DataRow(HttpAuthSchemes.None, new[] { Digest, Basic, Ok }, 200, 0, DisplayName = "Digest, then Basic")]
    [DataRow(HttpAuthSchemes.Basic, new[] { Digest, Ok }, 200, 0, DisplayName = "Basic picked by an earlier hop, then Digest")]
    [DataRow(HttpAuthSchemes.Basic, new[] { Both, Ok }, 401, 0, DisplayName = "Basic refused and offered again beside Digest")]
    [DataRow(HttpAuthSchemes.None, new[] { Digest, Basic, Digest, Ok }, 401, 1, DisplayName = "Digest again while its nonce is held")]
    [DataRow(HttpAuthSchemes.None, new[] { Digest, Basic, StaleDigest, Ok }, 200, 0, DisplayName = "Digest again, marked stale")]
    public async Task ExecuteAsync_AnswerIsRefused_PicksTheOtherSchemeOnlyWhenItIsNewlyOffered(HttpAuthSchemes picked, string[] responses, int expected, int problemLines)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Events = events,
            Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Any, AuthSchemePicked = picked },
        };
        TransferResult result = await HandlerOver(new TurnTakingConnection(65536, responses)).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, result.Report!.ResponseCode);
        Assert.AreEqual(problemLines, events.Info.Count(line => line == DigestProblem));
    }

    // The same rule for a forward proxy's 407 under --proxy-anyauth, measured with curl 8.24.0 (BL-7542).
    [TestMethod]
    [DataRow(HttpAuthSchemes.None, false, new[] { Basic, Digest, Ok }, 200, 0, HttpAuthSchemes.Digest, true, DisplayName = "Basic, then Digest")]
    [DataRow(HttpAuthSchemes.None, false, new[] { Digest, Basic, Ok }, 200, 0, HttpAuthSchemes.Basic, true, DisplayName = "Digest, then Basic")]
    [DataRow(HttpAuthSchemes.Basic, false, new[] { Digest, Ok }, 200, 0, HttpAuthSchemes.Digest, true, DisplayName = "Basic picked by an earlier hop, then Digest")]
    [DataRow(HttpAuthSchemes.Basic, true, new[] { Digest, Ok }, 407, 1, HttpAuthSchemes.Basic, true, DisplayName = "Basic picked and a nonce left by an earlier hop, then Digest")]
    [DataRow(HttpAuthSchemes.Basic, true, new[] { StaleDigest, Ok }, 200, 0, HttpAuthSchemes.Digest, true, DisplayName = "Basic picked and a nonce left by an earlier hop, then Digest marked stale")]
    [DataRow(HttpAuthSchemes.Digest, false, new[] { Basic, Ok }, 200, 0, HttpAuthSchemes.Basic, false, DisplayName = "Digest picked by an earlier hop, then Basic")]
    [DataRow(HttpAuthSchemes.Basic, false, new[] { Both, Ok }, 407, 0, HttpAuthSchemes.Basic, true, DisplayName = "Basic refused and offered again beside Digest")]
    [DataRow(HttpAuthSchemes.None, false, new[] { Digest, Basic, Digest, Ok }, 407, 1, HttpAuthSchemes.Basic, true, DisplayName = "Digest again while its nonce is held")]
    [DataRow(HttpAuthSchemes.None, false, new[] { Digest, Basic, StaleDigest, Ok }, 200, 0, HttpAuthSchemes.Digest, true, DisplayName = "Digest again, marked stale")]
    public async Task ExecuteAsync_ProxyRefusesTheAnswer_PicksTheOtherSchemeOnlyWhenItIsNewlyOffered(
        HttpAuthSchemes picked, bool holdsNonce, string[] responses, int expected, int problemLines, HttpAuthSchemes pickedAfter, bool holdsNonceAfter)
    {
        RecordingTransferEvents events = new();
        TurnTakingConnection connection = new(65536, [.. responses.Select(response => response.Replace("401", "407", StringComparison.Ordinal).Replace("WWW-", "Proxy-", StringComparison.Ordinal))]);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions
            {
                ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "proxy.test", 3128, new NetworkCredential("u", "p")),
                ProxyAuthSchemePicked = picked,
                HoldsProxyDigestNonce = holdsNonce,
            },
        };

        TransferResult result = await HandlerOver(connection).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, result.Report!.ResponseCode);
        Assert.AreEqual(problemLines, events.Info.Count(line => line == DigestProblem));
        Assert.AreEqual(pickedAfter, result.Report.ProxyAuthSchemePicked);
        Assert.AreEqual(holdsNonceAfter, result.Report.HoldsProxyDigestNonce);
        Assert.IsFalse(result.Report.HoldsDigestNonce);
    }

    // curl 8.24.0 keeps the server's nonce over a redirect to the same origin and over --retry (measured, BL-7542).
    [TestMethod]
    [DataRow(true, 401, 1)]
    [DataRow(false, 200, 0)]
    public async Task ExecuteAsync_BasicRefusedByDigest_IsAnsweredUnlessAnEarlierHopLeftANonce(bool holdsNonce, int expected, int problemLines)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Events = events,
            Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Any, AuthSchemePicked = HttpAuthSchemes.Basic, HoldsDigestNonce = holdsNonce },
        };

        TransferResult result = await HandlerOver(new TurnTakingConnection(65536, Digest, Ok)).ExecuteAsync(context);

        Assert.AreEqual(expected, result.Report!.ResponseCode);
        Assert.AreEqual(problemLines, events.Info.Count(line => line == DigestProblem));
        Assert.IsTrue(result.Report.HoldsDigestNonce);
    }

    private static HttpProtocolHandler HandlerOver(TurnTakingConnection connection)
    {
        ScriptedTokenSource tokens = new();
        RankedHttpAuthenticator authenticator = new(
            new BasicAndBearerAuthenticator(Encoding.UTF8),
            new DigestAuthenticator(Encoding.UTF8, () => "0"),
            new NegotiateHttpAuthenticator(tokens),
            new NtlmHttpAuthenticator(tokens, matchesSspiBuild: false));
        return new(QueueConnector.For(connection), authenticator, null, HttpAuthSchemes.Any);
    }
}

using System.Net;
using System.Text;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what follows a 401 to a request that sent a Basic or Digest answer under <c>--anyauth</c>, as measured
/// with curl 8.24.0 on Windows and Linux (BL-7518).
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
        ScriptedTokenSource tokens = new();
        RankedHttpAuthenticator authenticator = new(
            new BasicAndBearerAuthenticator(Encoding.UTF8),
            new DigestAuthenticator(Encoding.UTF8, () => "0"),
            new NegotiateHttpAuthenticator(tokens),
            new NtlmHttpAuthenticator(tokens, matchesSspiBuild: false));

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new TurnTakingConnection(65536, responses)), authenticator, null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, result.Report!.ResponseCode);
        Assert.AreEqual(problemLines, events.Info.Count(line => line == DigestProblem));
    }
}

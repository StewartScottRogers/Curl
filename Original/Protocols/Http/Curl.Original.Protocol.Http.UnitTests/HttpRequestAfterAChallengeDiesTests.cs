using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what a transfer reports when the request that answers a challenge gets no response: <c>%{http_code}</c>, <c>%{content_type}</c> and <c>%{num_headers}</c> stay the
/// challenge's, as in curl 8.24.0 on Windows and Linux (BL-7518).
/// </summary>
[TestClass]
public sealed class HttpRequestAfterAChallengeDiesTests
{
    [TestMethod]
    public async Task ExecuteAsync_AnsweredRequestGetsNoResponse_ReportsTheChallengesStatus()
    {
        const string challenge = "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nConnection: close\r\nContent-Type: a/b\r\nContent-Length: 0\r\n\r\n";
        QueueConnector connector = QueueConnector.For(new TurnTakingConnection(65536, challenge), new ScriptedConnection([], 65536));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Any },
        };

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.AreEqual(HttpVersion.Version11, result.Report.HttpVersion);
        Assert.AreEqual("a/b", result.Report.ContentType);
        Assert.AreEqual(4, result.Report.HeaderCount);
    }

    [TestMethod]
    [DataRow("401 U", "Basic realm=\"r\"")]
    [DataRow("407 P", null)]
    public async Task ExecuteAsync_ReconnectForTheAnswerRefused_LeavesThe401sChallengesUnanswered(string status, string? challenge)
    {
        string name = status.StartsWith("401", StringComparison.Ordinal) ? "WWW-Authenticate" : "Proxy-Authenticate";
        TurnTakingConnection connection = new(65536, $"HTTP/1.1 {status}\r\n{name}: Basic realm=\"r\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        QueueConnector connector = new(ConnectResult.Connected(connection), ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Any,
                ForwardProxy = status.StartsWith("407", StringComparison.Ordinal) ? new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, new NetworkCredential("u", "p")) : null,
            },
        };

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode, result.ErrorMessage);
        Assert.IsFalse(result.Report!.FailedBeforeRequest);
        CollectionAssert.AreEqual(challenge is null ? [] : new[] { challenge }, result.Report.ChallengesLeftUnanswered.ToArray());
        CollectionAssert.AreEqual(challenge is null ? new[] { "Basic realm=\"r\"" } : [], result.Report.ProxyChallengesLeftUnanswered?.Challenges.ToArray() ?? []);
        Assert.AreEqual(challenge is null ? 407 : 401, result.Report.ResponseCode);
        Assert.AreEqual(3, result.Report.HeaderCount);
        Assert.IsGreaterThan(0, result.Report.HeaderSize);
        Assert.IsGreaterThan(0, result.Report.RequestSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectedHopConnectRefused_DoesNotReportThatNoRequestWasSent()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { RedirectsFollowed = 1 },
        };

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw")).ExecuteAsync(context);

        Assert.IsFalse(result.Report!.FailedBeforeRequest);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectRefused_ReportsTheAuthenticationItStartedWith()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Any,
                AuthSchemePicked = HttpAuthSchemes.Digest,
                ProxyAuthSchemePicked = HttpAuthSchemes.Basic,
                KeptDigestAuthorization = "Digest kept",
                KeptProxyDigestAuthorization = "Digest proxy",
                HoldsDigestNonce = true,
                HoldsProxyDigestNonce = true,
                DigestStaysAvailable = true,
            },
        };

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        TransferReport report = result.Report!;
        Assert.IsTrue(report.FailedBeforeRequest);
        Assert.AreEqual(HttpAuthSchemes.Digest, report.AuthSchemePicked);
        Assert.AreEqual(HttpAuthSchemes.Basic, report.ProxyAuthSchemePicked);
        Assert.AreEqual("Digest kept", report.DigestAuthorizationSent);
        Assert.AreEqual("Digest proxy", report.ProxyDigestAuthorizationSent);
        Assert.IsTrue(report.HoldsDigestNonce);
        Assert.IsTrue(report.HoldsProxyDigestNonce);
        Assert.IsTrue(report.DigestStaysAvailable);
    }
}

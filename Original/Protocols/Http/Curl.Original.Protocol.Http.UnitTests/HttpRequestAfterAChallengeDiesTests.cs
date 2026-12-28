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
}

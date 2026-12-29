using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins how an answer an earlier transfer kept is resent: with an authenticator that keeps a refused answer's nonce, a 401 to
/// it is answered once more, as libcurl 8.24.0's SSPI build answers it; otherwise, or after a redirect, it ends the transfer (BL-7596).
/// </summary>
[TestClass]
public sealed class HttpKeptRefusedDigestAnswerTests
{
    [TestMethod]
    [DataRow(true, 0, 2)]
    [DataRow(true, 1, 1)]
    [DataRow(false, 0, 1)]
    public async Task ExecuteAsync_KeptAnswerRefused_ResendsItOnlyWhereItsNonceIsKept(bool keepsNonce, int redirectsFollowed, int requests)
    {
        const string refused = "HTTP/1.1 401 X\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"n\"\r\nContent-Length: 0\r\n\r\n";
        TurnTakingConnection connection = new(65536, refused, refused);
        QueueConnector connector = QueueConnector.For(connection, connection);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Digest,
                KeptDigestAuthorization = "Digest kept",
                DigestStaysAvailable = true,
                HoldsDigestNonce = true,
                RedirectsFollowed = redirectsFollowed,
            },
        };

        await new HttpProtocolHandler(connector, new RepeatingAuthenticator("Digest new") { KeepsNonceOfRefusedDigestAnswer = keepsNonce }).ExecuteAsync(context);

        Assert.AreEqual(requests, connection.Written.Split("Authorization: Digest kept").Length - 1);
    }
}

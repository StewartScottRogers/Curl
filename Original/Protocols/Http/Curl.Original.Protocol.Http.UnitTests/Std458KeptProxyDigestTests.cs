using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-458: with <c>--proxy-digest</c> or <c>--proxy-anyauth</c> and no tunnel, a followed redirect's request sends the
/// proxy's Digest answer an earlier hop sent, before any challenge, so the proxy asks once, as curl 8.23.0 does.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string KeptProxyDigest = "Digest username=\"u\", realm=\"r\", nonce=\"n\", nc=00000001";

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest, true, DisplayName = "Digest allowed")]
    [DataRow(HttpAuthSchemes.Basic, false, DisplayName = "Digest not allowed")]
    public async Task ExecuteAsync_KeptProxyDigestAuthorization_IsSentBeforeAnyChallengeWhenDigestIsAllowed(HttpAuthSchemes proxyAuthSchemes, bool sendsIt)
    {
        TurnTakingConnection connection = new(65536, ProxyOkHead + "ok");
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new OriginAndProxyAuthenticator(null, null, null), proxyAuthSchemes: proxyAuthSchemes);

        TransferResult result = await handler.ExecuteAsync(ProxyContext(
            "http://Example.com/a", new MemoryStream(), new HttpRequestOptions { ForwardProxy = LoopbackProxy, KeptProxyDigestAuthorization = KeptProxyDigest }));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(sendsIt, connection.Written.Contains("Proxy-Authorization: " + KeptProxyDigest + "\r\n", StringComparison.Ordinal));
        Assert.AreEqual(sendsIt ? KeptProxyDigest : null, result.Report!.ProxyDigestAuthorizationSent);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoKeptProxyDigestAuthorization_SendsNoProxyAuthorizationWithDigestAllowed()
    {
        TurnTakingConnection connection = new(65536, ProxyOkHead + "ok");
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new OriginAndProxyAuthenticator(null, null, null), proxyAuthSchemes: HttpAuthSchemes.Digest);

        TransferResult result = await handler.ExecuteAsync(ProxyContext("http://Example.com/a", new MemoryStream(), new HttpRequestOptions { ForwardProxy = LoopbackProxy }));

        Assert.IsFalse(connection.Written.Contains("Proxy-Authorization", StringComparison.Ordinal));
        Assert.IsNull(result.Report!.ProxyDigestAuthorizationSent);
    }
}

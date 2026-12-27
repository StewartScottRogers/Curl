using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

/// <summary>
/// STD-550 (BL-7041, ADR-1998): what each HTTP version option offers through ALPN, measured with curl 8.24.0 on both builds.
/// </summary>
[TestClass]
public sealed class HttpVersionMappingAlpnOfferTests
{
    [TestMethod]
    [DataRow(HttpVersion.Http10, "http/1.0,http/1.1")]
    [DataRow(HttpVersion.Http11, "http/1.1")]
    [DataRow(HttpVersion.Http2, "h2,http/1.1")]
    [DataRow(HttpVersion.Http2PriorKnowledge, "h2")]
    [DataRow(HttpVersion.None, "h2,http/1.1")]
    [DataRow(HttpVersion.Http2Tls, "h2,http/1.1")]
    [DataRow(HttpVersion.Http3, "h2,http/1.1")]
    [DataRow(HttpVersion.Http3Only, "h2,http/1.1")]
    [DataRow((HttpVersion)99, "http/1.1")]
    public void HttpOverTlsApplicationProtocolsOf_VersionOption_OffersWhatCurlOffers(HttpVersion version, string expected) =>
        Assert.AreEqual(expected, string.Join(',', HttpVersionMapping.HttpOverTlsApplicationProtocolsOf(version)));
}

using System.Security.Authentication;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-401 parts (b) and (c) (BL-6677): curl 8.18.0's OpenSSL build writes <c>ALPN: curl offers</c> ahead of the
/// traced ClientHello, so the handshake's own lines leave the offer out once it has been reported, and a handshake
/// the server ended prints nothing else.
/// </summary>
[TestClass]
public sealed class FitnessStd401PartsBcdTests
{
    private static readonly string[] AlpnLines = ["ALPN: curl offers h2,http/1.1"];

    [TestMethod]
    public void TlsHandshake_OpenSslOfferAlreadyReported_PrintsNoSecondOffer()
    {
        var handshake = Negotiated() with { AlpnOfferReported = true };

        string[] lines = [.. TransferEventInfoText.TlsHandshake(handshake, TlsBackend.OpenSsl)];

        Assert.AreEqual("SSL connection using TLSv1.2 / ECDHE-RSA-AES256-GCM-SHA384 / [blank] / UNDEF", lines[0]);
        Assert.IsFalse(lines.Any(line => line.Contains("curl offers", StringComparison.Ordinal)));
        Assert.AreEqual("ALPN: server did not agree on a protocol. Uses default.", lines[1]);
    }

    [TestMethod]
    public void TlsHandshake_OpenSslOfferNotYetReported_PrintsTheOfferFirst()
    {
        string[] lines = [.. TransferEventInfoText.TlsHandshake(Negotiated(), TlsBackend.OpenSsl)];

        Assert.AreEqual(AlpnLines[0], lines[0]);
    }

    [TestMethod]
    public void TlsHandshake_OpenSslFailedWithNothingNegotiatedAfterTheOfferWasReported_PrintsNothing()
    {
        var handshake = Negotiated() with { ProtocolVersion = SslProtocols.None, Failed = true, AlpnOfferReported = true };

        Assert.IsEmpty(TransferEventInfoText.TlsHandshake(handshake, TlsBackend.OpenSsl));
    }

    [TestMethod]
    public void TlsHandshake_OpenSslFailedWithNothingNegotiatedBeforeTheOfferWasReported_PrintsTheOffer()
    {
        var handshake = Negotiated() with { ProtocolVersion = SslProtocols.None, Failed = true };

        CollectionAssert.AreEqual(AlpnLines, TransferEventInfoText.TlsHandshake(handshake, TlsBackend.OpenSsl).ToArray());
    }

    private static TlsHandshakeEvent Negotiated() => new()
    {
        ProtocolVersion = SslProtocols.Tls12,
        CipherSuite = System.Net.Security.TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = ["h2", "http/1.1"],
        ServerCertificate = null,
        CertificateVerified = false,
        PeerCertificateChain = [],
    };
}

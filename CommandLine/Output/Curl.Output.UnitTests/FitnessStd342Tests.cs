using System.Security.Authentication;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-342 (BL-6497): the order of <c> public key hash:</c> among the Schannel build's lines,
/// measured with System32 curl 8.23.0 (Schannel) -v --cacert --pinnedpubkey sha256//... against
/// openssl s_server -www: the hash comes before "added N certificate(s) from CA file", and again
/// after each "renegotiating SSL/TLS connection".
/// </summary>
[TestClass]
public sealed class FitnessStd342Tests
{
    private const string Hash = "sha256//Vw0y/4uotlN8h4p2y/B1xDC2m2/cHGz6gDW8r3foAoc=";

    [TestMethod]
    public void TlsHandshake_SchannelWithAPinAndACacert_PrintsTheHashBeforeTheCaFileAndHostNameLines()
    {
        string[] actual = [.. TransferEventInfoText.TlsHandshake(Handshake() with { PinnedPublicKeyHash = Hash }, TlsBackend.Schannel)];

        string[] expected =
        [
            "ALPN: curl offers http/1.1",
            " public key hash: " + Hash,
            "schannel: added 1 certificate(s) from CA file 'root.pem'",
            "schannel: connection hostname (localhost) validated against certificate name (localhost)",
            "ALPN: server did not agree on a protocol. Uses default.",
        ];
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void TlsHandshake_SchannelWithAPinAndNoCaFileLoadedOnAFailedHandshake_PrintsTheHashAndNoAddedLine()
    {
        string[] actual = [.. TransferEventInfoText.TlsHandshake(
            Handshake() with { PinnedPublicKeyHash = Hash, Failed = true, CaCertificateFile = null, CaCertificateCount = 0, VerifiedHostName = null },
            TlsBackend.Schannel)];

        CollectionAssert.AreEqual(new[] { "ALPN: curl offers http/1.1", " public key hash: " + Hash }, actual);
    }

    [TestMethod]
    public void TlsMessage_TicketAfterAPinnedCaFileHandshake_PrintsTheHashAfterRenegotiatingAndBeforeTheStoreLine()
    {
        TlsMessageEvent ticket = new()
        {
            ProtocolVersion = 0x0304,
            Sent = false,
            ContentType = TlsContentType.Handshake,
            Bytes = new byte[] { 4 },
            RenegotiatedHandshake = Handshake() with { PinnedPublicKeyHash = Hash },
        };

        string[] actual = [.. TransferEventInfoText.TlsMessage(ticket, TlsBackend.Schannel)];

        string[] expected =
        [
            "schannel: remote party requests renegotiation",
            "schannel: renegotiating SSL/TLS connection",
            " public key hash: " + Hash,
            "schannel: reusing certificate store from cache",
            "schannel: connection hostname (localhost) validated against certificate name (localhost)",
            "schannel: SSL/TLS connection renegotiated",
        ];
        CollectionAssert.AreEqual(expected, actual);
    }

    private static TlsHandshakeEvent Handshake() => new()
    {
        ProtocolVersion = SslProtocols.Tls13,
        CipherSuite = null,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = ["http/1.1"],
        ServerCertificate = null,
        CertificateVerified = true,
        VerifiedHostName = "localhost",
        CaCertificateFile = "root.pem",
        CaCertificateCount = 1,
    };
}

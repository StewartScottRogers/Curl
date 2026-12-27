using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-495 (BL-6912): curl's Schannel build echoes the certificate info <c>-w</c> turns on as <c>-v</c> info lines,
/// after the ALPN lines of a handshake and after the host name check of each renegotiation (measured with System32
/// curl 8.23.0 against <c>openssl s_server -www</c>: <c>*    Subject: CN=localhost</c> through <c>*    Cert: -----BEGIN
/// CERTIFICATE-----</c>, the PEM block unprefixed and followed by a blank line).
/// </summary>
[TestClass]
public sealed class FitnessStd495Tests
{
    private static readonly byte[] Certificate = NewCertificate();

    [TestMethod]
    public void FormatInfoLines_Certificate_PutsThreeSpacesAndALabelBeforeEachRecord()
    {
        var lines = PeerCertificateText.FormatInfoLines(Certificate);

        Assert.AreEqual("   Subject: CN=localhost", lines[0]);
        Assert.AreEqual("   Issuer: CN=localhost", lines[1]);
        Assert.AreEqual("   Version: 2", lines[2]);
        Assert.IsTrue(lines[3].StartsWith("   Serial Number: ", StringComparison.Ordinal));
        Assert.IsTrue(lines.Any(line => line.StartsWith("   Start Date: ", StringComparison.Ordinal) && line.EndsWith(" GMT", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void FormatInfoLines_Certificate_EndsWithThePemRecordThatSpansLines()
    {
        var pem = PeerCertificateText.FormatInfoLines(Certificate)[^1];

        Assert.IsTrue(pem.StartsWith("   Cert: -----BEGIN CERTIFICATE-----\n", StringComparison.Ordinal));
        Assert.IsTrue(pem.EndsWith("\n-----END CERTIFICATE-----\n", StringComparison.Ordinal));
    }

    [TestMethod]
    public void FormatInfoLines_UnreadableCertificate_IsEmpty()
    {
        Assert.AreEqual(0, PeerCertificateText.FormatInfoLines(new byte[] { 1, 2, 3 }).Count);
    }

    [TestMethod]
    public void TlsHandshake_SchannelWithCertificateInfo_EchoesTheCertificatesAfterTheAlpnLines()
    {
        var lines = TransferEventInfoText.TlsHandshake(Handshake(), TlsBackend.Schannel, echoesCertificateInfo: true);

        Assert.AreEqual("ALPN: curl offers http/1.1", lines[0]);
        Assert.AreEqual("ALPN: server did not agree on a protocol. Uses default.", lines[1]);
        Assert.AreEqual("   Subject: CN=localhost", lines[2]);
        Assert.IsTrue(lines[^1].StartsWith("   Cert: -----BEGIN CERTIFICATE-----", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TlsHandshake_SchannelWithoutCertificateInfo_EchoesNothing()
    {
        var lines = TransferEventInfoText.TlsHandshake(Handshake(), TlsBackend.Schannel);

        CollectionAssert.AreEqual(new[] { "ALPN: curl offers http/1.1", "ALPN: server did not agree on a protocol. Uses default." }, lines.ToArray());
    }

    [TestMethod]
    public void TlsHandshake_SchannelFailedHandshakeWithCertificateInfo_EchoesNothing()
    {
        var lines = TransferEventInfoText.TlsHandshake(Handshake() with { Failed = true }, TlsBackend.Schannel, echoesCertificateInfo: true);

        CollectionAssert.AreEqual(new[] { "ALPN: curl offers http/1.1" }, lines.ToArray());
    }

    [TestMethod]
    public void TlsMessage_SchannelRenegotiationWithCertificateInfo_EchoesTheCertificatesBeforeRenegotiated()
    {
        var ticket = new TlsMessageEvent
        {
            ProtocolVersion = 0x0304,
            Sent = false,
            ContentType = TlsContentType.Handshake,
            Bytes = new byte[] { 4, 0, 0, 0 },
            RenegotiatedHandshake = Handshake(),
        };

        var lines = TransferEventInfoText.TlsMessage(ticket, TlsBackend.Schannel, echoesCertificateInfo: true);

        Assert.AreEqual("schannel: renegotiating SSL/TLS connection", lines[1]);
        Assert.AreEqual("   Subject: CN=localhost", lines[2]);
        Assert.AreEqual("schannel: SSL/TLS connection renegotiated", lines[^1]);
    }

    [TestMethod]
    public void ReportTlsHandshake_VerboseWriterEchoingCertificateInfo_WritesTheRecordsAfterAnInfoPrefix()
    {
        using var output = new MemoryStream();
        var writer = new VerboseTransferEventWriter(output, writesDataLines: true, TlsBackend.Schannel) { EchoesCertificateInfo = true };

        writer.ReportTlsHandshake(Handshake());

        var text = Encoding.UTF8.GetString(output.ToArray());
        StringAssert.Contains(text, "*    Subject: CN=localhost\n");
        StringAssert.Contains(text, "-----END CERTIFICATE-----\n\n");
    }

    [TestMethod]
    public void ReportTlsHandshake_TraceWriterEchoingCertificateInfo_WritesTheRecords()
    {
        using var output = new MemoryStream();
        var writer = new TraceTransferEventWriter(output, TraceDumpFormat.TextOnly, writesTimestamps: false, TimeProvider.System, TlsBackend.Schannel) { EchoesCertificateInfo = true };

        writer.ReportTlsHandshake(Handshake());

        StringAssert.Contains(Encoding.UTF8.GetString(output.ToArray()), "*    Subject: CN=localhost\n");
    }

    // Measured with curl 8.24.0 and 8.23.0: the key size is in brackets here, where %{certs} has `RSA Public Key:2048`.
    [TestMethod]
    public void FormatInfoLines_RsaOrEcKey_PutsItsBitsInBrackets()
    {
        CollectionAssert.Contains(PeerCertificateText.FormatInfoLines(Certificate).ToArray(), "   ECC Public Key (256 bits)");
        CollectionAssert.Contains(PeerCertificateText.FormatInfoLines(NewRsaCertificate("CN=rsa")).ToArray(), "   RSA Public Key (2048 bits)");
    }

    [TestMethod]
    public void TlsHandshake_SchannelWithCertificateInfoOfAChain_EchoesTheServersOwnCertificateAlone()
    {
        var handshake = Handshake() with { SentCertificates = [Certificate, NewRsaCertificate("CN=issuer")] };

        var lines = TransferEventInfoText.TlsHandshake(handshake, TlsBackend.Schannel, echoesCertificateInfo: true);

        CollectionAssert.AreEqual(PeerCertificateText.FormatInfoLines(Certificate).ToArray(), lines.Skip(2).ToArray());
    }

    [TestMethod]
    public void TlsHandshake_SchannelWithCertificateInfoOfNoCertificate_EchoesNothing()
    {
        var lines = TransferEventInfoText.TlsHandshake(Handshake() with { SentCertificates = [] }, TlsBackend.Schannel, echoesCertificateInfo: true);

        Assert.HasCount(2, lines);
    }

    private static byte[] NewRsaCertificate(string subject)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        return certificate.RawData;
    }

    private static TlsHandshakeEvent Handshake() => new()
    {
        ProtocolVersion = SslProtocols.Tls12,
        CipherSuite = null,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = ["http/1.1"],
        ServerCertificate = null,
        CertificateVerified = true,
        SentCertificates = [Certificate],
    };

    private static byte[] NewCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        return certificate.RawData;
    }
}

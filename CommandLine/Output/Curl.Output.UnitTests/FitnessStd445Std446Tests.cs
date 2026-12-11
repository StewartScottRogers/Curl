using System.Net.Security;
using System.Security.Authentication;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-445 and STD-446 (BL-6709), measured with System32 curl 8.23.0 against <c>openssl s_server</c>: a <c>--cacert</c>
/// file that adds no certificate is named by a <c>did not add any certificates</c> line, and under <c>-k</c> the file is
/// never loaded, so neither the <c>added</c> or <c>did not add</c> line nor the renegotiation's <c>reusing certificate
/// store from cache</c> line is printed.
/// </summary>
[TestClass]
public sealed class FitnessStd445Std446Tests
{
    private static TlsHandshakeEvent Handshake() => new()
    {
        ProtocolVersion = SslProtocols.Tls13,
        CipherSuite = TlsCipherSuite.TLS_AES_256_GCM_SHA384,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = ["http/1.1"],
        ServerCertificate = null,
        CertificateVerified = true,
        CaCertificateFile = "empty.pem",
        CaCertificateCount = 0,
    };

    [TestMethod]
    public void Lines_FailedHandshakeWithACaFileThatAddedNothing_NamesTheFile() =>
        CollectionAssert.AreEqual(
            new[] { "schannel: did not add any certificates from CA file 'empty.pem'" },
            SchannelVerificationText.Lines(Handshake() with { Failed = true, VerifiedHostName = "localhost" }).ToArray());

    [TestMethod]
    public void Lines_CaFileWithCertificatesUnderInsecure_PrintsNoCaLine() =>
        Assert.IsEmpty(SchannelVerificationText.Lines(Handshake() with { CaCertificateCount = 2, VerifiedHostName = null }));

    [TestMethod]
    public void Lines_CaFileThatAddedNothingUnderInsecure_PrintsNoCaLine() =>
        Assert.IsEmpty(SchannelVerificationText.Lines(Handshake() with { VerifiedHostName = null }));

    [TestMethod]
    public void Lines_CompletedHandshakeWithACaFileThatAddedNothing_NamesTheFileBeforeTheHostCheck()
    {
        var lines = SchannelVerificationText.Lines(Handshake() with { VerifiedHostName = "127.0.0.1" });

        CollectionAssert.AreEqual(
            new[]
            {
                "schannel: did not add any certificates from CA file 'empty.pem'",
                "schannel: connection hostname (127.0.0.1) matched cert's IP address!",
            },
            lines.ToArray());
    }

    [TestMethod]
    public void RenegotiationLines_CaFileUnderInsecure_HasNoStoreLine()
    {
        var lines = SchannelRenegotiationText.Lines(Ticket(Handshake() with { VerifiedHostName = null }));

        CollectionAssert.AreEqual(
            new[]
            {
                "schannel: remote party requests renegotiation",
                "schannel: renegotiating SSL/TLS connection",
                "schannel: SSL/TLS connection renegotiated",
            },
            lines.ToArray());
    }

    [TestMethod]
    public void RenegotiationLines_CaFileWithPeerVerification_ReusesTheStore()
    {
        var lines = SchannelRenegotiationText.Lines(Ticket(Handshake() with { VerifiedHostName = "127.0.0.1" }));

        CollectionAssert.Contains(lines.ToArray(), "schannel: reusing certificate store from cache");
    }

    private static TlsMessageEvent Ticket(TlsHandshakeEvent renegotiated) =>
        new()
        {
            ProtocolVersion = 0x0304,
            ContentType = TlsContentType.Handshake,
            Bytes = new byte[] { 4 },
            Sent = false,
            RenegotiatedHandshake = renegotiated,
        };
}

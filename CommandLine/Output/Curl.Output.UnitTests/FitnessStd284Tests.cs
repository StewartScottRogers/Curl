using System.Security.Authentication;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-284 (BL-6441): with a <c>--cacert</c> file, curl's Schannel build prints
/// <c>added N certificate(s) from CA file</c> before the failure text when the chain is refused
/// (revoked, revocation unknown, untrusted root), measured with System32 curl 8.23.0.
/// </summary>
[TestClass]
public sealed class FitnessStd284Tests
{
    [TestMethod]
    public void TlsHandshake_SchannelBuildFailedHandshakeWithACaFile_PrintsTheAddedLineAfterTheAlpnOffer()
    {
        var handshake = new TlsHandshakeEvent
        {
            ProtocolVersion = SslProtocols.Tls12,
            CipherSuite = null,
            NegotiatedApplicationProtocol = null,
            OfferedApplicationProtocols = ["http/1.1"],
            ServerCertificate = null,
            CertificateVerified = false,
            VerifiedHostName = "localhost",
            CaCertificateFile = "ca/root_ca.crt",
            CaCertificateCount = 1,
            Failed = true,
        };

        var lines = TransferEventInfoText.TlsHandshake(handshake, TlsBackend.Schannel);

        Assert.AreEqual("ALPN: curl offers http/1.1", lines[0]);
        Assert.AreEqual("schannel: added 1 certificate(s) from CA file 'ca/root_ca.crt'", lines[1]);
        Assert.DoesNotContain("validated", string.Join('\n', lines));
    }
}

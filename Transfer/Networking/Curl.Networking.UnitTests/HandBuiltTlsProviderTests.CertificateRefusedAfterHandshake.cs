using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

// STD-250 (BL-6385): with --cacert curl's Schannel build validates the server certificate once
// the handshake is over, so the hand-built client holds the verifier's rejection back and
// refuses it when the handshake completes; the OpenSSL build refuses it inside the handshake.
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertThatDoesNotAnchorTheServerCertificateOnACompletedHandshake_RefusesItWithExit60AfterTheHandshake()
    {
        using var pki = new OcspTestPki();
        using var otherRoot = CreateUnrelatedRoot();
        var options = new TlsClientOptions(CaCertificateFile: WriteFile("other-ca.pem", otherRoot.ExportCertificatePem()), SkipRevocationCheck: true);
        var testServer = new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData] };

        var (result, plaintextDisposed) = await HandshakeWithTestServerAsync(Provider(options, SchannelBuild), testServer);

        ActConnectResult(result);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        Assert.IsNull(result.Connection);
        Assert.IsTrue(plaintextDisposed);
    }

    [TestMethod]
    public void Verify_WithARejectionHeldBackUntilTheHandshakeEnds_AcceptsAndKeepsTheRejection()
    {
        var verifier = Verifier(deferRejection: true);

        var verdict = verifier.Verify(new ServerCertificateChain([], CertificateHost, null));

        Assert.IsTrue(verdict.IsAccepted);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verifier.DeferredRejection!.Value.ExitCode);
    }

    [TestMethod]
    public void Verify_WithoutARejectionHeldBack_RejectsAndKeepsNothing()
    {
        var verifier = Verifier(deferRejection: false);

        var verdict = verifier.Verify(new ServerCertificateChain([], CertificateHost, null));

        Assert.IsFalse(verdict.IsAccepted);
        Assert.IsNull(verifier.DeferredRejection);
    }

    private static HandBuiltCertificateVerifier Verifier(bool deferRejection) =>
        new(new ServerCertificateVerification(new TlsClientOptions(), SchannelBuild, TimeProvider.System), null, [], null, CertificateHost)
        {
            DefersRejectionUntilHandshakeEnds = deferRejection,
        };

    // A unique subject per call: the Windows chain engine caches certificates by name (BL-6275).
    private static X509Certificate2 CreateUnrelatedRoot()
    {
        using var key = RSA.Create(2048);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest($"CN=STD250 Unrelated Root {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
    }
}

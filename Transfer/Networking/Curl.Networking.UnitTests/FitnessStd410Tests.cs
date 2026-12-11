using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding STD-410 (BL-6640): the verifier says it refused a chain for its broken-digest
/// signature, so the hand-built client does not report the <c>--cacert</c> file that curl's Schannel
/// build never loaded. The provider-level event is pinned in
/// <c>HandBuiltTlsProviderTests.BrokenDigestBeforeCaFile</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd410Tests
{
    private static HandBuiltCertificateVerifier Verifier(bool refusesBrokenDigest) =>
        new(new ServerCertificateVerification(new TlsClientOptions(Insecure: true), true, TimeProvider.System), null, [], null, "localhost")
        {
            RefusesBrokenDigestSignatures = refusesBrokenDigest,
        };

    private static ServerCertificateChain SelfSignedChain()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return new ServerCertificateChain([certificate.RawData], "localhost", null);
    }

    [TestMethod]
    public void BrokenDigestSignatureRefused_BeforeAnyVerify_IsFalse() =>
        Assert.IsFalse(Verifier(refusesBrokenDigest: true).BrokenDigestSignatureRefused);

    [TestMethod]
    public void BrokenDigestSignatureRefused_SchannelBuildAndASha256Chain_IsFalse()
    {
        var verifier = Verifier(refusesBrokenDigest: true);

        verifier.Verify(SelfSignedChain());

        Assert.IsFalse(verifier.BrokenDigestSignatureRefused);
    }

    [TestMethod]
    public void BrokenDigestSignatureRefused_NotSchannelBuild_IsFalse()
    {
        var verifier = Verifier(refusesBrokenDigest: false);

        verifier.Verify(SelfSignedChain());

        Assert.IsFalse(verifier.BrokenDigestSignatureRefused);
    }
}

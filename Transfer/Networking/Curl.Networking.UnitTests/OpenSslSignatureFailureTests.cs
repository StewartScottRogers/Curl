using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Protocol.Abstractions;
using ServerCertificateChain = Curl.Tls.ServerCertificateChain;
using TlsAlertDescription = Curl.Tls.TlsAlertDescription;

namespace Curl.Networking;

/// <summary>The connect errors curl 8.24.0 on OpenSSL 4.1.1 gives for a wrongly signed chain (BL-7223).</summary>
[TestClass]
public sealed class OpenSslSignatureFailureTests
{
    private const string Prefix = "TLS connect error: error:";

    [TestMethod]
    public void MessageOf_AnEcdsaIssuerWithAnotherKey_IsTheProvidersFailure()
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        Assert.AreEqual(Prefix + "030000EA:digital envelope routines::provider signature failure", OpenSslSignatureFailure.MessageOf(leaf, impostor));
    }

    [TestMethod]
    [DataRow(false, "0200008A:rsa routines::invalid padding")]
    [DataRow(true, "invalid")]
    public void MessageOf_AnRsaIssuerWithAnotherKey_NamesWhatTheDecryptedBlockShows(bool isPss, string expected)
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root, isPss);
        var signature = new BigInteger(leaf.RawData.AsSpan(leaf.RawData.Length - 256), isUnsigned: true, isBigEndian: true);
        using var other = KeyWithModulusAbove(signature);
        using var impostor = Root(other);

        var message = OpenSslSignatureFailure.MessageOf(leaf, impostor);

        StringAssert.StartsWith(message, Prefix + "020000");
        StringAssert.Contains(message, expected);
        Assert.IsTrue(OpenSslSignatureFailure.Is(message));
    }

    [TestMethod]
    [DataRow(false, "02000068:rsa routines::bad signature")]
    [DataRow(true, "02000068:rsa routines::bad signature")]
    public void MessageOf_AnRsaBlockWhosePaddingReads_IsABadSignature(bool isPss, string expected)
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root, isPss);

        Assert.AreEqual(Prefix + expected, OpenSslSignatureFailure.MessageOf(leaf, root));
    }

    [TestMethod]
    public void MessageOf_APssSignatureUnderOtherKeys_NamesTheFirstOrTheLastOctet()
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root, isPss: true);
        var signature = new BigInteger(leaf.RawData.AsSpan(leaf.RawData.Length - 256), isUnsigned: true, isBigEndian: true);
        var seen = new HashSet<string>();

        while (seen.Count < 2)
        {
            using var other = KeyWithModulusAbove(signature);
            using var impostor = Root(other);
            seen.Add(OpenSslSignatureFailure.MessageOf(leaf, impostor));
        }

        CollectionAssert.AreEquivalent(
            new[] { Prefix + "02000085:rsa routines::first octet invalid", Prefix + "02000086:rsa routines::last octet invalid" }, seen.ToArray());
    }

    [TestMethod]
    public void MessageOf_AChainWithAWronglySignedCertificate_JudgesItByItsIssuersKey()
    {
        using var signer = RSA.Create(2048);
        using var other = RSA.Create(3072);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        var message = OpenSslSignatureFailure.MessageOf([(leaf, true), (impostor, false), (root, false)]);

        Assert.AreEqual(Prefix + "02000077:rsa routines::wrong signature length", message);
    }

    [TestMethod]
    public void MessageOf_AnRsaIssuerOfAnotherKeySize_IsAWrongSignatureLength()
    {
        using var signer = RSA.Create(2048);
        using var other = RSA.Create(3072);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        Assert.AreEqual(Prefix + "02000077:rsa routines::wrong signature length", OpenSslSignatureFailure.MessageOf(leaf, impostor));
    }

    [TestMethod]
    public void MessageOf_ASignatureNotBelowTheModulus_IsTooLargeForIt()
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root);
        var der = leaf.RawData;
        der.AsSpan(der.Length - 256).Fill(0xFF);
        using var changed = X509CertificateLoader.LoadCertificate(der);

        Assert.AreEqual(Prefix + "02000084:rsa routines::data too large for modulus", OpenSslSignatureFailure.MessageOf(changed, root));
    }

    [TestMethod]
    public void MessageOf_AChainMarkingNoCertificate_IsTheProvidersFailure()
    {
        using var chain = new X509Chain();

        Assert.AreEqual(Prefix + "030000EA:digital envelope routines::provider signature failure", OpenSslSignatureFailure.MessageOf(chain));
    }

    [TestMethod]
    public void Is_AnotherConnectError_IsFalse() =>
        Assert.IsFalse(OpenSslSignatureFailure.Is(Prefix + "0A000126:SSL routines::unexpected eof while reading"));

    // macOS's chain engine may leave the wrongly signed root out of the chain; the Judge path is pinned elsewhere.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(false, false, CurlExitCode.SslConnectError, "TLS connect error: error:030000EA:digital envelope routines::provider signature failure")]
    [DataRow(false, true, CurlExitCode.PeerFailedVerification, "SSL certificate problem: certificate signature failure")]
    [DataRow(true, false, CurlExitCode.PeerFailedVerification, "schannel: ")]
    public void VerifyChain_ARootOfTheSameNameWithAnotherKey_EndsAsThatBuildsCurlDoes(bool matchesSchannelBuild, bool isOverQuic, CurlExitCode exitCode, string message)
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);
        var options = new TlsClientOptions(CaCertificateBlob: Encoding.ASCII.GetBytes(impostor.ExportCertificatePem()), SkipRevocationCheck: true);

        var verdict = new ServerCertificateVerification(options, matchesSchannelBuild, TimeProvider.System) { IsOverQuic = isOverQuic }.VerifyChain([leaf.RawData], "localhost");

        Assert.AreEqual(exitCode, verdict.ExitCode);
        StringAssert.StartsWith(verdict.ErrorMessage!, message);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public void Verify_AWronglySignedChainInTheOpenSslBuild_AlertsDecryptErrorWithVerifyResultOne()
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        policy.CustomTrustStore.Add(impostor);
        var verifier = new HandBuiltCertificateVerifier(new ServerCertificateVerification(new TlsClientOptions(), false, TimeProvider.System), policy, [], null, "localhost");

        var verdict = verifier.Verify(new ServerCertificateChain([leaf.RawData], "localhost", null));

        Assert.IsFalse(verdict.IsAccepted);
        Assert.AreEqual(TlsAlertDescription.DecryptError, verifier.AlertRefusingChainInHandshake);
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, verifier.Observed.VerifyResult);
    }

    private static RSA KeyWithModulusAbove(BigInteger value)
    {
        while (true)
        {
            var key = RSA.Create(2048);
            if (new BigInteger(key.ExportParameters(false).Modulus, isUnsigned: true, isBigEndian: true) > value)
            {
                return key;
            }

            key.Dispose();
        }
    }

    private static X509Certificate2 Root(ECDsa key) => SelfSigned(new CertificateRequest("CN=Test CA", key, HashAlgorithmName.SHA256));

    private static X509Certificate2 Root(RSA key) => SelfSigned(new CertificateRequest("CN=Test CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

    private static X509Certificate2 SelfSigned(CertificateRequest request)
    {
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
    }

    // Signed by the issuer's key, with no key identifiers, so only the signature tells two roots of one name apart.
    private static X509Certificate2 Leaf(X509Certificate2 issuer, bool isPss = false)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var rsa = issuer.GetRSAPrivateKey();
        using var ecdsa = issuer.GetECDsaPrivateKey();
        var generator = rsa is null
            ? X509SignatureGenerator.CreateForECDsa(ecdsa!)
            : X509SignatureGenerator.CreateForRSA(rsa, isPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1);
        return request.Create(issuer.SubjectName, generator, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), [1, 2, 3]);
    }
}

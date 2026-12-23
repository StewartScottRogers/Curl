using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class SigstoreVerificationTests
{
    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    private readonly SigstoreFixture fulcio = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [TestCleanup]
    public void CleanUp()
    {
        fulcio.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    public void FailureOf_ASignatureByTheIdentityUnderTheRoot_IsNone_SigstoreClientSpecVerification()
    {
        using var certificate = fulcio.Issue(signer);

        Assert.IsNull(Verify(Bundle(certificate), SigstoreFixture.Email, SigstoreFixture.Issuer));
        Assert.IsNull(Verify(Bundle(certificate), SigstoreFixture.Email, null));
    }

    [TestMethod]
    public void FailureOf_AnIssuedCertificateBesideTheRoot_IsTakenAsAnIntermediateAndStillVerifies()
    {
        using var certificate = fulcio.Issue(signer);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var intermediate = fulcio.Issue(other);

        Assert.IsNull(SigstoreVerification.FailureOf(Artifact, Bundle(certificate), fulcio.TrustedRoot with { CertificateAuthorities = [new([fulcio.Root, intermediate], ValidityPeriod.Always)] }, SigstoreFixture.Email, null));
    }

    [TestMethod]
    public void FailureOf_AnotherDigestAlgorithm_Fails()
    {
        using var certificate = fulcio.Issue(signer);

        StringAssert.Contains(Verify(Bundle(certificate, algorithm: "SHA2_384"), SigstoreFixture.Email, null), "SHA-2 digest");
    }

    [TestMethod]
    public void FailureOf_ACertificateFromAnotherRoot_Fails_FulcioChain()
    {
        using SigstoreFixture other = new();
        using var certificate = other.Issue(signer);

        StringAssert.Contains(Verify(Bundle(certificate), SigstoreFixture.Email, null), "chain");
    }

    [TestMethod]
    public void FailureOf_LoggedAfterTheCertificateExpired_Fails_FulcioShortLivedCertificates()
    {
        using var certificate = fulcio.Issue(signer);
        var late = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact), integratedTime: "1790857000")))!;

        StringAssert.Contains(Verify(late, SigstoreFixture.Email, null), "chain");
    }

    [TestMethod]
    public void FailureOf_AnUnreadableCertificate_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        using TimestampAuthorityFixture authority = new();
        var bundle = Bundle(certificate);
        bundle = bundle with { Certificates = [[1, 2, 3]], LogEntries = [], TimestampResponses = [authority.Respond(bundle.Signature)] };

        StringAssert.Contains(SigstoreVerification.FailureOf(Artifact, bundle, fulcio.TrustedRoot with { TimestampAuthorities = [authority.Trusted] }, SigstoreFixture.Email, null), "chain");
    }

    [TestMethod]
    public void FailureOf_ACertificateBesideTheSigningOne_FailsOnlyWhenItIsARoot_BundleSpecX509CertificateChain()
    {
        using var certificate = fulcio.Issue(signer);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var intermediate = fulcio.Issue(other);
        var bundle = Bundle(certificate);

        Assert.IsNull(Verify(bundle with { Certificates = [certificate.RawData, intermediate.RawData, [1, 2, 3]] }, SigstoreFixture.Email, null));
        Assert.AreEqual(
            "the bundle contains a root certificate, which the Sigstore bundle format forbids",
            Verify(bundle with { Certificates = [certificate.RawData, intermediate.RawData, fulcio.Root.RawData] }, SigstoreFixture.Email, null));
    }

    [TestMethod]
    [DataRow("1.3.132.0.34", "SHA384", "SHA2_384")]
    [DataRow("1.3.132.0.35", "SHA512", "SHA2_512")]
    public void FailureOf_ASignatureByAKeyOfAnotherCurve_VerifiesOnlyWithTheCurvesHash_SigstoreAlgorithmRegistry(string curve, string hash, string algorithm)
    {
        using var key = ECDsa.Create(ECCurve.CreateFromValue(curve));
        using var certificate = fulcio.Issue(key);
        MessageSignature message = new(algorithm, CryptographicOperations.HashData(new HashAlgorithmName(hash), Artifact), key.SignData(Artifact, new HashAlgorithmName(hash), DSASignatureFormat.Rfc3279DerSequence));

        Assert.IsNull(VerifyUnlogged(certificate, message));
        StringAssert.Contains(VerifyUnlogged(certificate, message with { Signature = SigstoreFixture.Sign(key, Artifact) }), "signature does not verify");
    }

    [TestMethod]
    public void FailureOf_ASignatureByAnotherKey_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        StringAssert.Contains(Verify(Bundle(certificate, SigstoreFixture.Sign(other, Artifact)), SigstoreFixture.Email, null), "signature");
    }

    [TestMethod]
    public void FailureOf_ACertificateWithAnRsaKey_Fails()
    {
        using var rsa = RSA.Create(2048);
        using var certificate = fulcio.Issue(rsa);

        StringAssert.Contains(Verify(Bundle(certificate), SigstoreFixture.Email, null), "signature");
    }

    [TestMethod]
    public void FailureOf_AnotherIssuer_Fails_FulcioIssuerExtension()
    {
        using var certificate = fulcio.Issue(signer);

        StringAssert.Contains(Verify(Bundle(certificate), SigstoreFixture.Email, "https://other.example.com"), "issuer");
    }

    [TestMethod]
    public void FailureOf_AnIssuerExtensionThatIsNotDer_FailsOnTheIssuer_FulcioOid1_8()
    {
        using var certificate = fulcio.Issue(signer, issuerV2: null, undecodedIssuerV2: Encoding.UTF8.GetBytes(SigstoreFixture.Issuer));

        Assert.AreEqual($"the bundle's certificate does not name the issuer {SigstoreFixture.Issuer}", Verify(Bundle(certificate), SigstoreFixture.Email, SigstoreFixture.Issuer));
    }

    private SigstoreBundle Bundle(X509Certificate2 certificate, byte[]? signature = null, string algorithm = "SHA2_256") =>
        SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, signature ?? SigstoreFixture.Sign(signer, Artifact), algorithm: algorithm)))!;

    // A trusted root without a log leaves only the certificate, the timestamp and the signature to judge.
    private string? VerifyUnlogged(X509Certificate2 certificate, SignedContent content)
    {
        using TimestampAuthorityFixture authority = new();
        SigstoreBundle bundle = new(true, [certificate.RawData], content, [], [authority.Respond(content.Signature)]);
        return SigstoreVerification.FailureOf(Artifact, bundle, fulcio.TrustedRoot with { TransparencyLogs = [], TimestampAuthorities = [authority.Trusted] }, SigstoreFixture.Email, null);
    }

    private string? Verify(SigstoreBundle bundle, string identity, string? issuer) =>
        SigstoreVerification.FailureOf(Artifact, bundle, fulcio.TrustedRoot, identity, issuer);
}

using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>A bundle signed with a managed key passes only with the key the user names (ADR-1772).</summary>
[TestClass]
public sealed class ManagedKeyBundleTests
{
    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    private readonly SigstoreFixture sigstore = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private byte[] PublicKey => signer.ExportSubjectPublicKeyInfo();

    [TestCleanup]
    public void CleanUp()
    {
        sigstore.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    public void FailureWithKeyOf_TheKeyThatSigned_VerifiesOnlyForTheArtifact()
    {
        var bundle = Bundle();

        Assert.IsNull(Failure(bundle, PublicKey));
        Assert.AreEqual("the download's SHA-2 digest is not the bundle's message digest", SigstoreVerification.FailureWithKeyOf([1], bundle, sigstore.TrustedRoot, new(PublicKey)));
    }

    [TestMethod]
    public void FailureWithKeyOf_ARsaPssOrEd25519phSignature_VerifiesOnlyForItsKeyAndArtifact()
    {
        using var rsa = RSA.Create(2048);
        AssertVerifiesOnlyForItsKeyAndArtifact(rsa.ExportSubjectPublicKeyInfo(), Artifact, rsa.SignData(Artifact, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));

        // RFC 8032 section 7.3, TEST abc.
        AssertVerifiesOnlyForItsKeyAndArtifact(
            Convert.FromHexString("302a300506032b6570032100ec172b93ad5e563bf4932c70e1245034c35467ef2efd4d64ebf819683467e2bf"),
            Encoding.ASCII.GetBytes("abc"),
            Convert.FromHexString("98a70222f0b8121aa9d30f813d683f809e462b469c7ff87639499bb94e6dae4131f85042463c2a355a2003d062adf5aaa10b8c61e636062aaad11c2a26083406"));

        void AssertVerifiesOnlyForItsKeyAndArtifact(byte[] key, byte[] artifact, byte[] signature)
        {
            Assert.IsNull(FailureOfSigned(artifact, key));
            Assert.AreEqual("the bundle's signature does not verify with the key of --sigstore-key", FailureOfSigned(artifact, PublicKey));
            Assert.AreEqual("the bundle's signature does not verify with the key of --sigstore-key", FailureOfSigned([.. artifact, 0], key));

            string? FailureOfSigned(byte[] signed, byte[] trusted) =>
                SigstoreVerification.FailureWithKeyOf(signed, SigstoreBundle.Parse(Encoding.UTF8.GetBytes(sigstore.KeyBundle(key, signed, signature)))!, sigstore.TrustedRoot, new(trusted));
        }
    }
    [TestMethod]
    public void FailureWithKeyOf_AnotherKey_FailsWhateverTheBundleHints()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.AreEqual("the bundle's signature does not verify with the key of --sigstore-key", Failure(Bundle(), other.ExportSubjectPublicKeyInfo()));
    }

    [TestMethod]
    public void FailureOf_ABundleOfTheOtherKind_Fails()
    {
        using var certificate = sigstore.Issue(signer);
        var certified = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(sigstore.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact))))!;

        Assert.AreEqual("the bundle is signed with a certificate's key, not with the key of --sigstore-key", Failure(certified, PublicKey));
        Assert.AreEqual(
            "the bundle is signed with a managed key, and --sigstore-key does not name it",
            SigstoreVerification.FailureOf(Artifact, Bundle(), sigstore.TrustedRoot, SigstoreFixture.Email, null));
    }

    [TestMethod]
    public void FailureWithKeyOf_ALogEntryForAnotherVerifier_ProvesNoTime()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var bundle = Bundle();
        var body = SigstoreFixture.HashedRekord(PemEncoding.WriteString("PUBLIC KEY", other.ExportSubjectPublicKeyInfo()), Artifact, bundle.Signature);
        var entry = bundle.LogEntries[0] with { CanonicalizedBody = body, SignedTimestamp = sigstore.SignEntryTimestamp(body, "1790856300", "1"), InclusionProof = sigstore.ProofOf(body) };

        StringAssert.Contains(Failure(bundle with { LogEntries = [entry] }, PublicKey), "does not prove when it was signed");
    }

    [TestMethod]
    public void FailureWithKeyOf_ARekorV2EntryThatNamesTheKey_VerifiesWithATrustedTimestamp()
    {
        using TimestampAuthorityFixture authority = new();
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var trustedRoot = sigstore.TrustedRoot with { TimestampAuthorities = [authority.Trusted] };
        var bundle = Bundle();

        Assert.IsNull(SigstoreVerification.FailureWithKeyOf(Artifact, WithEntry(PublicKey), trustedRoot, new(PublicKey)));
        StringAssert.Contains(SigstoreVerification.FailureWithKeyOf(Artifact, WithEntry(other.ExportSubjectPublicKeyInfo()), trustedRoot, new(PublicKey)), "not for the bundle's signature");

        SigstoreBundle WithEntry(byte[] logged)
        {
            var body = SigstoreFixture.HashedRekordVersion2(logged, Artifact, bundle.Signature);
            return bundle with
            {
                LogEntries = [bundle.LogEntries[0] with { CanonicalizedBody = body, SignedTimestamp = [], InclusionProof = sigstore.ProofOf(body) }],
                TimestampResponses = [authority.Respond(bundle.Signature)],
            };
        }
    }

    [TestMethod]
    public void FailureWithKeyOf_ATimestampThatDoesNotVerify_Fails()
    {
        using TimestampAuthorityFixture authority = new();

        Assert.AreEqual(
            "the bundle's RFC 3161 timestamp is not one a trusted authority made over its signature",
            SigstoreVerification.FailureWithKeyOf(Artifact, Bundle() with { TimestampResponses = [authority.Respond([1])] }, sigstore.TrustedRoot with { TimestampAuthorities = [authority.Trusted] }, new(PublicKey)));
    }

    private SigstoreBundle Bundle() =>
        SigstoreBundle.Parse(Encoding.UTF8.GetBytes(sigstore.KeyBundle(PublicKey, Artifact, SigstoreFixture.Sign(signer, Artifact))))!;

    private string? Failure(SigstoreBundle bundle, byte[] key) =>
        SigstoreVerification.FailureWithKeyOf(Artifact, bundle, sigstore.TrustedRoot, new(key));
}

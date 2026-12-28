using Curl.Cryptography;

namespace Curl.Extension.MlDsaCertificates.UnitTests;

[TestClass]
public sealed class MlDsaCertificateCheckHookTests
{
    private static readonly MlDsa Root44 = TestCertificate.KeyPair(MlDsaParameterSet.MlDsa44, 1);

    private static readonly MlDsa Leaf44 = TestCertificate.KeyPair(MlDsaParameterSet.MlDsa44, 2);

    [TestMethod]
    [DataRow(MlDsaParameterSet.MlDsa44, MlDsaAlgorithmIdentifiers.MlDsa44)]
    [DataRow(MlDsaParameterSet.MlDsa65, MlDsaAlgorithmIdentifiers.MlDsa65)]
    [DataRow(MlDsaParameterSet.MlDsa87, MlDsaAlgorithmIdentifiers.MlDsa87)]
    public async Task RefusalOfAsync_LeafAndSelfSignedRootOfEachParameterSet_LetsTheChainStand(MlDsaParameterSet parameterSet, string oid)
    {
        using MlDsa root = TestCertificate.KeyPair(parameterSet, 3);
        TestCertificate leaf = new() { SignatureOid = oid, KeyOid = oid, PublicKey = TestCertificate.PublicKeyOf(root) };
        TestCertificate self = new() { Subject = "issuer", SignatureOid = oid, KeyOid = oid, PublicKey = TestCertificate.PublicKeyOf(root) };

        string? refusal = await new MlDsaCertificateCheckHook(_ => [], TimeProvider.System).RefusalOfAsync([leaf.SignedBy(root), self.SignedBy(root)], "example.com", 443, CancellationToken.None);

        Assert.IsNull(refusal);
    }

    [TestMethod]
    public void Option_IsTheExtensionsOption()
    {
        Assert.AreSame(MlDsaCertificatesExtension.Option, new MlDsaCertificateCheckHook(_ => [], TimeProvider.System).Option);
    }

    [TestMethod]
    public void RefusalOf_SelfSignedLeafWithoutVersion_LetsItStand()
    {
        TestCertificate self = new() { Subject = "issuer", WithVersion = false, PublicKey = TestCertificate.PublicKeyOf(Root44) };

        Assert.IsNull(RefusalOf([self.SignedBy(Root44)]));
    }

    [TestMethod]
    public void RefusalOf_RsaIntermediateAboveTheMlDsaLeaf_LeavesTheRsaLinkToCurl()
    {
        TestCertificate leaf = new() { PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        TestCertificate intermediate = new() { Subject = "issuer", Issuer = "rsa root", SignatureOid = TestCertificate.Sha256WithRsa, SignatureHasParameters = true, PublicKey = TestCertificate.PublicKeyOf(Root44) };

        Assert.IsNull(RefusalOf([leaf.SignedBy(Root44), intermediate.WithSignature(intermediate.ToBeSigned(), new byte[256])]));
    }

    [TestMethod]
    public void RefusalOf_NoCertificate_RefusesAsNotMlDsaSigned()
    {
        Assert.AreEqual("--mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)", RefusalOf([]));
    }

    [TestMethod]
    public void RefusalOf_RsaSignedLeaf_RefusesAsNotMlDsaSigned()
    {
        TestCertificate leaf = new() { SignatureOid = TestCertificate.Sha256WithRsa, KeyOid = TestCertificate.RsaEncryption, PublicKey = [1, 2, 3] };

        Assert.AreEqual("--mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)", RefusalOf([leaf.WithSignature(leaf.ToBeSigned(), new byte[256])]));
    }

    [TestMethod]
    public void RefusalOf_NotACertificate_NamesItsPosition()
    {
        TestCertificate leaf = new() { PublicKey = TestCertificate.PublicKeyOf(Leaf44) };

        Assert.AreEqual("--mldsa-verify: certificate 1 of the server's chain is not a DER X.509 certificate", RefusalOf([leaf.SignedBy(Root44), new byte[] { 0x30, 0x01 }]));
    }

    [TestMethod]
    public void RefusalOf_SignatureAlgorithmWithParameters_RefusesUnderRfc9881Section2()
    {
        TestCertificate leaf = new() { Subject = "issuer", SignatureHasParameters = true, PublicKey = TestCertificate.PublicKeyOf(Root44) };

        StringAssert.Contains(RefusalOf([leaf.SignedBy(Root44)]), "certificate 0's ML-DSA signature algorithm has parameters");
    }

    [TestMethod]
    public void RefusalOf_TbsSignatureFieldDiffersFromTheOuterAlgorithm_RefusesUnderRfc5280()
    {
        TestCertificate leaf = new() { Subject = "issuer", ToBeSignedSignatureOid = MlDsaAlgorithmIdentifiers.MlDsa65, PublicKey = TestCertificate.PublicKeyOf(Root44) };

        StringAssert.Contains(RefusalOf([leaf.SignedBy(Root44)]), "differs from its tbsCertificate's");
    }

    [TestMethod]
    public void RefusalOf_IssuerNotSent_RefusesBecauseTheSignatureCannotBeVerified()
    {
        TestCertificate leaf = new() { PublicKey = TestCertificate.PublicKeyOf(Leaf44) };

        Assert.AreEqual(
            "--mldsa-verify: the issuer of certificate 0 is neither in the server's chain nor a root the transfer trusts, so its ML-DSA signature cannot be verified",
            RefusalOf([leaf.SignedBy(Root44)]));
    }

    [TestMethod]
    public void RefusalOf_NoCertificateNamedAsTheIssuer_Refuses()
    {
        TestCertificate leaf = new() { PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        TestCertificate other = new() { Subject = "someone else", Issuer = "someone else", PublicKey = TestCertificate.PublicKeyOf(Root44) };

        Assert.AreEqual(
            "--mldsa-verify: the issuer of certificate 0 is neither in the server's chain nor a root the transfer trusts, so its ML-DSA signature cannot be verified",
            RefusalOf([leaf.SignedBy(Root44), other.SignedBy(Root44)]));
    }

    [TestMethod]
    [DataRow(MlDsaAlgorithmIdentifiers.MlDsa65, false, 1312)]
    [DataRow(TestCertificate.RsaEncryption, false, 1312)]
    [DataRow(MlDsaAlgorithmIdentifiers.MlDsa44, true, 1312)]
    [DataRow(MlDsaAlgorithmIdentifiers.MlDsa44, false, 1311)]
    public void RefusalOf_IssuerKeyNotOfTheSignaturesParameterSet_RefusesUnderRfc9881Section4(string keyOid, bool keyHasParameters, int keyLength)
    {
        TestCertificate leaf = new() { PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        TestCertificate root = new() { Subject = "issuer", Issuer = "rsa root", SignatureOid = TestCertificate.Sha256WithRsa, KeyOid = keyOid, KeyHasParameters = keyHasParameters, PublicKey = TestCertificate.PublicKeyOf(Root44)[..keyLength] };

        Assert.AreEqual(
            "--mldsa-verify: the issuer of certificate 0 has no ML-DSA-44 public key (RFC 9881 section 4)",
            RefusalOf([leaf.SignedBy(Root44), root.WithSignature(root.ToBeSigned(), new byte[256])]));
    }

    [TestMethod]
    public void RefusalOf_SignedByAnotherKey_RefusesUnderFips204Algorithm3()
    {
        TestCertificate self = new() { Subject = "issuer", PublicKey = TestCertificate.PublicKeyOf(Root44) };

        Assert.AreEqual(
            "--mldsa-verify: the ML-DSA-44 signature of certificate 0 does not verify (FIPS 204 algorithm 3)",
            RefusalOf([self.SignedBy(Leaf44)]));
    }

    [TestMethod]
    public void RefusalOf_SignatureWithANonEmptyContext_DoesNotVerify()
    {
        TestCertificate self = new() { Subject = "issuer", PublicKey = TestCertificate.PublicKeyOf(Root44) };
        byte[] toBeSigned = self.ToBeSigned();
        byte[] signature = new byte[MlDsa.GetSignatureSize(MlDsaParameterSet.MlDsa44)];
        Root44.SignDataDeterministic(toBeSigned, [1], signature);

        StringAssert.Contains(RefusalOf([self.WithSignature(toBeSigned, signature)]), "does not verify");
    }

    [TestMethod]
    public void RefusalOf_SignatureOfTheWrongLength_DoesNotVerify()
    {
        TestCertificate self = new() { Subject = "issuer", PublicKey = TestCertificate.PublicKeyOf(Root44) };

        StringAssert.Contains(RefusalOf([self.WithSignature(self.ToBeSigned(), new byte[100])]), "does not verify");
    }

    [TestMethod]
    public void RefusalOf_TamperedTbsCertificate_DoesNotVerify()
    {
        TestCertificate self = new() { Subject = "issuer", PublicKey = TestCertificate.PublicKeyOf(Root44) };
        byte[] signed = self.SignedBy(Root44);
        TestCertificate renamed = self with { Subject = "issuex", Issuer = "issuex" };
        byte[] signature = new byte[MlDsa.GetSignatureSize(MlDsaParameterSet.MlDsa44)];
        Root44.SignDataDeterministic(self.ToBeSigned(), [], signature);

        Assert.IsNull(RefusalOf([signed]));
        StringAssert.Contains(RefusalOf([renamed.WithSignature(renamed.ToBeSigned(), signature)]), "does not verify");
    }

    [TestMethod]
    public async Task RefusalOfAsync_IntermediateSentWithoutTheTrustedRoot_LetsTheChainStand()
    {
        TestCertificate leaf = new() { Issuer = "intermediate", PublicKey = TestCertificate.PublicKeyOf(Root44) };
        TestCertificate intermediate = new() { Subject = "intermediate", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        List<byte[]> lookedUp = [];
        MlDsaCertificateCheckHook hook = new(name =>
        {
            lookedUp.Add(name.ToArray());
            return [SelfSignedRoot(Root44)];
        }, TimeProvider.System);

        string? refusal = await hook.RefusalOfAsync([leaf.SignedBy(Leaf44), intermediate.SignedBy(Root44)], "example.com", 443, CancellationToken.None);

        Assert.IsNull(refusal);
        CollectionAssert.AreEqual(CertificateFields.Read(intermediate.SignedBy(Root44))!.Issuer.ToArray(), lookedUp.Single());
    }

    [TestMethod]
    public void RefusalOf_TrustedRootOfThatNameWithAnotherKey_DoesNotVerify()
    {
        TestCertificate leaf = new() { Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(Leaf44) };

        Assert.AreEqual(
            "--mldsa-verify: the ML-DSA-44 signature of certificate 0 does not verify (FIPS 204 algorithm 3)",
            RefusalOf([leaf.SignedBy(Root44)], SelfSignedRoot(Leaf44)));
    }

    [TestMethod]
    public void RefusalOf_ARenewedTrustedRootBesideItsPredecessor_LetsTheChainStand()
    {
        TestCertificate leaf = new() { Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(Leaf44) };

        Assert.IsNull(RefusalOf([leaf.SignedBy(Root44)], SelfSignedRoot(Leaf44), SelfSignedRoot(Root44)));
    }

    [TestMethod]
    public void RefusalOf_TrustedCertificateThatIsNoRoot_RefusesBecauseTheChainEndsBelowARoot()
    {
        TestCertificate leaf = new() { Issuer = "intermediate", PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        TestCertificate intermediate = new() { Subject = "intermediate", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(Root44) };

        StringAssert.Contains(RefusalOf([leaf.SignedBy(Root44)], intermediate.SignedBy(Root44), new byte[] { 0x30, 0x01 }), "nor a root the transfer trusts");
    }

    // EXT-334: RFC 8446 section 4.4.2 allows extraneous certificates and any order after the server's own.
    [TestMethod]
    [DataRow(new[] { 0, 3, 1, 2 }, DisplayName = "an unrelated certificate before the intermediate")]
    [DataRow(new[] { 0, 2, 1 }, DisplayName = "the root before the intermediate")]
    [DataRow(new[] { 0, 0, 1, 2 }, DisplayName = "the leaf sent twice")]
    [DataRow(new[] { 0, 1, 3 }, DisplayName = "the root left out, an unrelated certificate last")]
    public void RefusalOf_ExtraAndOutOfOrderCertificates_LetTheChainStand(int[] order)
    {
        ReadOnlyMemory<byte>[] certificates = [Leaf(), Intermediate(), SelfSignedRoot(Root44), Unrelated()];

        Assert.IsNull(RefusalOf([.. order.Select(index => certificates[index])], SelfSignedRoot(Root44)));
    }

    [TestMethod]
    public void RefusalOf_AMissingLinkAmongExtraCertificates_Refuses() =>
        StringAssert.Contains(RefusalOf([Leaf(), Unrelated(), SelfSignedRoot(Root44)], SelfSignedRoot(Root44)), "issuer of certificate 0 is neither");

    [TestMethod]
    public void RefusalOf_AnIssuerOfTheRightNameWithTheWrongKey_Refuses() =>
        StringAssert.Contains(RefusalOf([Leaf(), Unrelated(), Intermediate(key: Intermediate44)]), "signature of certificate 0 does not verify");

    [TestMethod]
    public void RefusalOf_AForgedSignatureAboveTheLeaf_Refuses() =>
        StringAssert.Contains(RefusalOf([Leaf(), Unrelated(), Intermediate(signer: Leaf44)], SelfSignedRoot(Root44)), "signature of certificate 2 does not verify");

    [TestMethod]
    [DataRow(2026, DisplayName = "expired")]
    [DataRow(2035, DisplayName = "not yet valid")]
    public void RefusalOf_AnIssuerOutsideItsValidityPeriod_Refuses(int year)
    {
        DateTimeOffset edge = new(year, 6, 1, 0, 0, 0, TimeSpan.Zero);
        byte[] stale = year < 2030 ? Intermediate(notAfter: edge) : Intermediate(notBefore: edge);

        StringAssert.Contains(RefusalOf([Leaf(), stale], SelfSignedRoot(Root44)), "issuer of certificate 0 is outside its validity period");
        Assert.IsNull(RefusalOf([Leaf(), stale, Intermediate()], SelfSignedRoot(Root44)), "a renewed one beside it is enough");
    }

    [TestMethod]
    public void RefusalOf_CertificatesThatSignEachOtherInALoop_Refuses()
    {
        byte[] one = new TestCertificate { Subject = "a", Issuer = "b", PublicKey = TestCertificate.PublicKeyOf(Root44) }.SignedBy(Leaf44);
        byte[] two = new TestCertificate { Subject = "b", Issuer = "a", PublicKey = TestCertificate.PublicKeyOf(Leaf44) }.SignedBy(Root44);

        StringAssert.Contains(RefusalOf([one, two]), "issuer of certificate 1 is neither");
    }

    [TestMethod]
    public void RefusalOf_AnRsaSignedIntermediate_HasTheSignaturesAboveItChecked()
    {
        TestCertificate intermediate = new() { Subject = "issuer", Issuer = "root", SignatureOid = TestCertificate.Sha256WithRsa, PublicKey = TestCertificate.PublicKeyOf(Leaf44) };
        TestCertificate root = new() { Subject = "root", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(Root44) };

        StringAssert.Contains(RefusalOf([Leaf(), intermediate.WithSignature(intermediate.ToBeSigned(), new byte[256]), root.SignedBy(Leaf44)]), "certificate 2 does not verify");
    }

    private static readonly MlDsa Intermediate44 = TestCertificate.KeyPair(MlDsaParameterSet.MlDsa44, 4);

    private static readonly DateTimeOffset Now = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

    // The server's certificate, signed by the intermediate, whose key pair is Leaf44 and whose name is "issuer".
    private static byte[] Leaf() => new TestCertificate { PublicKey = TestCertificate.PublicKeyOf(Intermediate44) }.SignedBy(Leaf44);

    private static byte[] Intermediate(MlDsa? signer = null, MlDsa? key = null, DateTimeOffset? notBefore = null, DateTimeOffset? notAfter = null)
    {
        TestCertificate intermediate = new() { Subject = "issuer", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(key ?? Leaf44) };
        intermediate = intermediate with { NotBefore = notBefore ?? intermediate.NotBefore, NotAfter = notAfter ?? intermediate.NotAfter };
        return intermediate.SignedBy(signer ?? Root44);
    }

    private static byte[] Unrelated() =>
        new TestCertificate { Subject = "unrelated", Issuer = "unrelated", PublicKey = TestCertificate.PublicKeyOf(Intermediate44) }.SignedBy(Intermediate44);

    private static string? RefusalOf(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, params ReadOnlyMemory<byte>[] trusted) =>
        MlDsaCertificateCheckHook.RefusalOf(peerCertificates, _ => trusted, Now);

    private static byte[] SelfSignedRoot(MlDsa key) =>
        new TestCertificate { Subject = "root", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(key) }.SignedBy(key);
}

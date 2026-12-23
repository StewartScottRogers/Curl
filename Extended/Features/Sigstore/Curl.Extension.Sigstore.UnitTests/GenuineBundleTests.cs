using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>
/// Bundles made with Sigstore's own services, from the sigstore-conformance suite (<c>Samples/README.md</c> gives their
/// source): Rekor v1 entries of the public instance, and Rekor v2 entries with RFC 3161 timestamps of the staging one.
/// </summary>
[TestClass]
public sealed class GenuineBundleTests
{
    private const string Workflow = "https://github.com/sigstore-conformance/extremely-dangerous-public-oidc-beacon/.github/workflows/extremely-dangerous-oidc-beacon.yml@refs/heads/main";
    private const string WorkflowIssuer = "https://token.actions.githubusercontent.com";

    private const string ServiceAccount = "untrusted-sa@sigstore-conformance.iam.gserviceaccount.com";
    private const string ServiceAccountIssuer = "https://accounts.google.com";

    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes(
        "DO NOT MODIFY ME!\n\nthis is \"a.txt\", a sample input for sigstore-conformance's test suite.\n\nDO NOT MODIFY ME!\n");

    private static readonly byte[] IntotoSubject = Encoding.ASCII.GetBytes(
        "DO NOT MODIFY ME!\n\nthis is \"d.txt\", a sample input for sigstore-conformance's test suite.\n\nDO NOT MODIFY ME!\n");

    [TestMethod]
    [DataRow("happy-path-v0.1")]
    [DataRow("happy-path-v0.2")]
    [DataRow("happy-path-v0.3")]
    public void FailureOf_ARekorV1Bundle_Verifies_WithTheTrustedRootAndWithTheBuiltInLogKeys(string name)
    {
        var publicGood = TrustedRoot("public-good-trusted-root");

        Assert.IsNull(Failure(name, publicGood));
        Assert.IsNull(Failure(name, SigstoreTrustedRoot.PublicLogsOnly with { CertificateAuthorities = publicGood.CertificateAuthorities }));
    }

    [TestMethod]
    public void PublicLogsOnly_AreTheLogsOfThePublicTrustedRoot()
    {
        var publicGood = TrustedRoot("public-good-trusted-root");
        var builtIn = SigstoreTrustedRoot.PublicLogsOnly.TransparencyLogs.Single();

        CollectionAssert.AreEqual(publicGood.TransparencyLogs[0].LogId, builtIn.LogId);
        CollectionAssert.AreEqual(publicGood.TransparencyLogs[0].PublicKey, builtIn.PublicKey);
        CollectionAssert.AreEqual(publicGood.CertificateLogs.Select(Described).ToArray(), SigstoreTrustedRoot.PublicLogsOnly.CertificateLogs.Select(Described).ToArray());

        static string Described(CertificateLogKey log) => $"{Convert.ToHexString(log.LogId)} {Convert.ToHexString(log.PublicKey)} {log.ValidFor}";
    }

    [TestMethod]
    public void FailureOf_ACertificateLoggedWithExtensions_Verifies_Rfc6962CtExtensions()
    {
        Assert.IsNull(Failure("bundle-with-sct-with-extensions", TrustedRoot("sct-with-extensions-trusted-root")));
    }

    [TestMethod]
    public void FailureOf_ACertificateLoggedByALogTheTrustedRootDoesNotList_Fails_SigstoreClientSpec4_3()
    {
        Assert.AreEqual(
            "the bundle's certificate carries no signed certificate timestamp by a trusted certificate transparency log",
            Failure("invalid-ct-key_fail", TrustedRoot("invalid-ct-key-trusted-root")));
    }

    [TestMethod]
    public void FailureOf_AnInvalidSignedEntryTimestamp_FailsOnTheTime()
    {
        StringAssert.Contains(Failure("set-invalid-signature_fail", TrustedRoot("public-good-trusted-root")), "does not prove when it was signed");
    }

    [TestMethod]
    public void FailureOf_ASignedEntryTimestampAfterTheCertificateExpired_FailsOnTheChain()
    {
        StringAssert.Contains(
            Failure("integrated-time-in-future_fail", TrustedRoot("public-good-trusted-root"), "untrusted-sa@sigstore-conformance.iam.gserviceaccount.com", "https://accounts.google.com"),
            "when it was signed");
    }

    [TestMethod]
    [DataRow("rekor2-happy-path")]
    [DataRow("rekor2-timestamp-with-embedded-cert")]
    [DataRow("rekor2-checkpoint-multiple-cosigs")]
    public void FailureOf_ARekorV2BundleWithAnRfc3161Timestamp_Verifies(string name)
    {
        Assert.IsNull(Failure(name, TrustedRoot("staging-trusted-root")));
    }

    [TestMethod]
    [DataRow("rekor2-timestamp-payload-mismatch_fail", "RFC 3161 timestamp is not one a trusted authority made")]
    [DataRow("rekor2-timestamp-with-incorrect-time_fail", "chain")]
    public void FailureOf_ARekorV2BundleWithTheWrongTimestamp_Fails(string name, string reason)
    {
        StringAssert.Contains(Failure(name, TrustedRoot("staging-trusted-root")), reason);
    }

    [TestMethod]
    [DataRow("checkpoint-bad-keyhint_fail", "its checkpoint is not signed by the log")]
    [DataRow("checkpoint-wrong-roothash_fail", "its checkpoint does not state the log's name and the inclusion proof's tree")]
    [DataRow("invalid-checkpoint-signature_fail", "its checkpoint is not signed by the log")]
    [DataRow("invalid-inclusion-proof_fail", "its inclusion proof does not lead to its root hash")]
    [DataRow("inclusion-proof-corrupted-hash_fail", "its inclusion proof does not lead to its root hash")]
    public void FailureOf_AWrongInclusionProofOrCheckpoint_Fails_Rfc9162AndSignedNote(string name, string reason)
    {
        Assert.AreEqual("the bundle's transparency log entry does not verify: " + reason, Failure(name, TrustedRoot("public-good-trusted-root")));
    }

    [TestMethod]
    public void FailureOf_ARekorV2BundleWithoutItsInclusionProof_Fails()
    {
        Assert.AreEqual("the bundle's transparency log entry does not verify: it has no inclusion proof with a checkpoint", Failure("rekor2-no-inclusion-proof_fail", TrustedRoot("staging-trusted-root")));
    }

    [TestMethod]
    [DataRow("happy-path-v0.3-ephemeral-ecdsa-p384", "public-good-trusted-root", DisplayName = "hashedrekord 0.0.1")]
    [DataRow("rekor2-ephemeral-ecdsa-p384", "rekor2-p384-trusted-root", DisplayName = "hashedrekord 0.0.2")]
    public void FailureOf_AP384Sha384Bundle_Verifies_SigstoreAlgorithmRegistry(string name, string trustedRoot)
    {
        Assert.IsNull(Failure(name, TrustedRoot(trustedRoot), ServiceAccount, ServiceAccountIssuer));
    }

    [TestMethod]
    [DataRow("happy-path-intoto-in-dsse-v3", "public-good-trusted-root", DisplayName = "dsse 0.0.1")]
    [DataRow("rekor2-dsse-happy-path", "rekor2-dsse-trusted-root", DisplayName = "hashedrekord 0.0.2")]
    public void FailureOf_ADsseBundle_Verifies_SigstoreClientSpec4_4And4_5(string name, string trustedRoot)
    {
        Assert.IsNull(Failure(name, TrustedRoot(trustedRoot)));
    }

    [TestMethod]
    public void FailureOf_AP384DsseBundleInAP384Log_Verifies()
    {
        Assert.IsNull(Failure("dsse-sha256-subject-ephemeral-p384-key", TrustedRoot("local-p384-log-trusted-root"), ServiceAccount, ServiceAccountIssuer));
    }

    [TestMethod]
    public void FailureOf_ADsseBundleLoggedAsAnIntotoEntry_VerifiesOnlyForItsSubject()
    {
        var bundle = SigstoreBundle.Parse(Sample("intoto-with-custom-trust-root"))!;

        Assert.IsNull(SigstoreVerification.FailureOf(IntotoSubject, bundle, TrustedRoot("intoto-trusted-root"), Workflow, WorkflowIssuer));
        Assert.AreEqual(
            "the bundle's in-toto statement does not name the download's SHA-2 digest",
            SigstoreVerification.FailureOf(Artifact, bundle, TrustedRoot("intoto-trusted-root"), Workflow, WorkflowIssuer));
    }

    [TestMethod]
    public void FailureOf_ATimestampOutsideTheCertificatesLifetimeBesideASignedEntryTimestampInIt_Fails()
    {
        Assert.AreEqual(
            "the bundle's certificate does not chain to a trusted Fulcio root for code signing when it was signed",
            SigstoreVerification.FailureOf(IntotoSubject, SigstoreBundle.Parse(Sample("intoto-tsa-timestamp-outside-cert-validity_fail"))!, TrustedRoot("intoto-trusted-root"), Workflow, WorkflowIssuer));
    }

    [TestMethod]
    [DataRow("dsse-mismatch-envelope_fail")]
    [DataRow("dsse-mismatch-sig_fail")]
    [DataRow("dsse-invalid-sig_fail")]
    public void FailureOf_ADsseBundleWhoseLogEntryIsForAnotherEnvelopeOrSignature_Fails(string name)
    {
        StringAssert.Contains(Failure(name, TrustedRoot("public-good-trusted-root")), "does not prove when it was signed");
    }

    [TestMethod]
    public void FailureOf_ABundleWithARootCertificate_Fails_BundleSpecX509CertificateChain()
    {
        Assert.AreEqual("the bundle contains a root certificate, which the Sigstore bundle format forbids", Failure("bundle-with-root-cert_fail", TrustedRoot("public-good-trusted-root")));
    }

    [TestMethod]
    [DataRow("managed-key-happy-path", "public-good-trusted-root")]
    [DataRow("managed-key-happy-path-ecdsa-p384", "public-good-trusted-root")]
    [DataRow("managed-key-and-trusted-root", "managed-key-trusted-root")]
    public void FailureWithKeyOf_ABundleSignedWithAManagedKey_Verifies(string name, string trustedRoot)
    {
        Assert.IsNull(FailureWithKey(name, name, TrustedRoot(trustedRoot)));
    }

    [TestMethod]
    public void FailureWithKeyOf_AManagedKeyBundle_VerifiesWithTheBuiltInLogKeys()
    {
        Assert.IsNull(FailureWithKey("managed-key-happy-path", "managed-key-happy-path", SigstoreTrustedRoot.PublicLogsOnly));
    }

    [TestMethod]
    [DataRow("managed-key-wrong-key_fail", "managed-key-happy-path-ecdsa-p384", "does not verify with the key of --sigstore-key")]
    [DataRow("managed-key-timestamp-payload-mismatch_fail", "managed-key-timestamp-payload-mismatch_fail", "RFC 3161 timestamp is not one a trusted authority made")]
    public void FailureWithKeyOf_AWrongKeyOrTimestamp_Fails(string name, string key, string reason)
    {
        StringAssert.Contains(FailureWithKey(name, key, TrustedRoot("public-good-trusted-root")), reason);
    }

    // Its key.pub is damaged: not a point of the curve, which a platform may notice when it reads the key or only when it verifies.
    [TestMethod]
    public void Parse_TheDamagedKeyOfTheWrongKeyBundle_IsUnreadableOrVerifiesNothing()
    {
        Assert.IsTrue(
            ManagedKey.Parse(Encoding.ASCII.GetString(Resource("managed-key-wrong-key_fail.pub"))) is not { } key
            || SigstoreVerification.FailureWithKeyOf(Artifact, SigstoreBundle.Parse(Sample("managed-key-wrong-key_fail"))!, TrustedRoot("public-good-trusted-root"), key) is not null);
    }

    [TestMethod]
    public void FailureOf_AManagedKeyBundleWithoutAKeyFromTheUser_Fails()
    {
        Assert.AreEqual("the bundle is signed with a managed key, and --sigstore-key does not name it", Failure("managed-key-no-key_fail", TrustedRoot("public-good-trusted-root")));
    }

    private static string? FailureWithKey(string name, string key, SigstoreTrustedRoot trustedRoot) =>
        SigstoreVerification.FailureWithKeyOf(Artifact, SigstoreBundle.Parse(Sample(name))!, trustedRoot, ManagedKey.Parse(Encoding.ASCII.GetString(Resource(key + ".pub")))!);

    private static string? Failure(string name, SigstoreTrustedRoot trustedRoot, string identity = Workflow, string issuer = WorkflowIssuer) =>
        SigstoreVerification.FailureOf(Artifact, SigstoreBundle.Parse(Sample(name))!, trustedRoot, identity, issuer);

    private static SigstoreTrustedRoot TrustedRoot(string name) => SigstoreTrustedRoot.Parse(Sample(name))!;

    private static byte[] Sample(string name) => Resource(name + ".json");

    private static byte[] Resource(string file)
    {
        using var stream = typeof(GenuineBundleTests).Assembly.GetManifestResourceStream(file)!;
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}

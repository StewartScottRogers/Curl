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

    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes(
        "DO NOT MODIFY ME!\n\nthis is \"a.txt\", a sample input for sigstore-conformance's test suite.\n\nDO NOT MODIFY ME!\n");

    [TestMethod]
    [DataRow("happy-path-v0.1")]
    [DataRow("happy-path-v0.2")]
    [DataRow("happy-path-v0.3")]
    public void FailureOf_ARekorV1Bundle_Verifies_WithTheTrustedRootAndWithTheBuiltInLogKey(string name)
    {
        var publicGood = TrustedRoot("public-good-trusted-root");

        Assert.IsNull(Failure(name, publicGood));
        Assert.IsNull(Failure(name, SigstoreTrustedRoot.PublicRekorOnly with { CertificateAuthorities = publicGood.CertificateAuthorities }));
    }

    [TestMethod]
    public void PublicRekorOnly_IsTheLogOfThePublicTrustedRoot()
    {
        var genuine = TrustedRoot("public-good-trusted-root").TransparencyLogs[0];
        var builtIn = SigstoreTrustedRoot.PublicRekorOnly.TransparencyLogs.Single();

        CollectionAssert.AreEqual(genuine.LogId, builtIn.LogId);
        CollectionAssert.AreEqual(genuine.PublicKey, builtIn.PublicKey);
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
    public void FailureOf_ARekorV2BundleWithAnRfc3161Timestamp_Verifies(string name)
    {
        Assert.IsNull(Failure(name, TrustedRoot("staging-trusted-root")));
    }

    [TestMethod]
    [DataRow("rekor2-timestamp-payload-mismatch_fail", "does not prove when it was signed")]
    [DataRow("rekor2-timestamp-with-incorrect-time_fail", "chain")]
    public void FailureOf_ARekorV2BundleWithTheWrongTimestamp_Fails(string name, string reason)
    {
        StringAssert.Contains(Failure(name, TrustedRoot("staging-trusted-root")), reason);
    }

    private static string? Failure(string name, SigstoreTrustedRoot trustedRoot, string identity = Workflow, string issuer = WorkflowIssuer) =>
        SigstoreVerification.FailureOf(Artifact, SigstoreBundle.Parse(Sample(name))!, trustedRoot, identity, issuer);

    private static SigstoreTrustedRoot TrustedRoot(string name) => SigstoreTrustedRoot.Parse(Sample(name))!;

    private static byte[] Sample(string name)
    {
        using var stream = typeof(GenuineBundleTests).Assembly.GetManifestResourceStream(name + ".json")!;
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}

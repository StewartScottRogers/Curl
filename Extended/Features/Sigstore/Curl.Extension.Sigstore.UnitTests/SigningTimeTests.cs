using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>EXT-239: only an authenticated time may decide whether the short-lived signing certificate was valid.</summary>
[TestClass]
public sealed class SigningTimeTests
{
    private const string Unproven = "the bundle does not prove when it was signed: no trusted log's signed entry timestamp or trusted authority's RFC 3161 timestamp covers its signature";

    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    private readonly SigstoreFixture fulcio = new();

    private readonly TimestampAuthorityFixture authority = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [TestCleanup]
    public void CleanUp()
    {
        fulcio.Dispose();
        authority.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    [DataRow("{\"integratedTime\":\"1790856300\"}", DisplayName = "the reviewer's entry: a time and nothing else")]
    [DataRow("{\"integratedTime\":\"1790856300\",\"inclusionPromise\":null,\"inclusionProof\":{\"logIndex\":\"1\",\"rootHash\":\"AA==\",\"treeSize\":\"2\",\"hashes\":[],\"checkpoint\":{\"envelope\":\"log\"}}}", DisplayName = "an inclusion proof and checkpoint")]
    [DataRow("{\"integratedTime\":\"1790856300\",\"inclusionPromise\":{\"signedEntryTimestamp\":\"AA==\"}}", DisplayName = "a promise that names no log")]
    public void FailureOf_AnUnsignedIntegratedTime_Fails_Ext239(string entry)
    {
        using var certificate = fulcio.Issue(signer);
        var signature = SigstoreFixture.Sign(signer, Artifact);
        var json = $$"""
            {
              "mediaType": "application/vnd.dev.sigstore.bundle.v0.3+json",
              "verificationMaterial": { "certificate": { "rawBytes": "{{Convert.ToBase64String(certificate.RawData)}}" }, "tlogEntries": [ {{entry}} ] },
              "messageSignature": { "messageDigest": { "algorithm": "SHA2_256", "digest": "{{Convert.ToBase64String(SHA256.HashData(Artifact))}}" }, "signature": "{{Convert.ToBase64String(signature)}}" }
            }
            """;

        Assert.AreEqual(Unproven, Failure(SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json))!));
    }

    [TestMethod]
    public void FailureOf_AChangedPartOfTheLoggedEntry_Fails_SignedEntryTimestamp()
    {
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);
        var entry = bundle.LogEntries.Single();

        Assert.IsNull(Failure(bundle));
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [entry with { IntegratedTime = entry.IntegratedTime.AddSeconds(1) }] }));
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [entry with { LogIndex = 2 }] }));
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [entry with { CanonicalizedBody = [.. entry.CanonicalizedBody, (byte)' '] }] }));
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [entry with { SignedTimestamp = [] }] }));
    }

    [TestMethod]
    public void FailureOf_ASignedEntryTimestampOfAnotherEntry_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        using var otherCertificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);

        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = Bundle(certificate).LogEntries }), "another signature over the same artifact");
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [Logged(SigstoreFixture.HashedRekord(otherCertificate, Artifact, bundle.Signature))] }), "another certificate");
        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [Logged(SigstoreFixture.HashedRekord(certificate, [1], bundle.Signature))] }), "another artifact");
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("{}")]
    [DataRow("[]")]
    [DataRow("{\"apiVersion\":\"0.0.3\",\"kind\":\"hashedrekord\",\"spec\":{}}", DisplayName = "an unknown version")]
    [DataRow("{\"apiVersion\":\"0.0.1\",\"kind\":\"hashedrekord\",\"spec\":{\"data\":{\"hash\":{\"algorithm\":\"sha512\",\"value\":\"00\"}},\"signature\":{}}}")]
    [DataRow("{\"apiVersion\":\"0.0.1\",\"kind\":\"hashedrekord\",\"spec\":{\"data\":{\"hash\":{\"algorithm\":\"sha256\",\"value\":null}},\"signature\":{}}}")]
    [DataRow("{\"apiVersion\":\"0.0.1\",\"kind\":\"hashedrekord\",\"spec\":{\"data\":{\"hash\":{\"algorithm\":\"sha256\",\"value\":\"zz\"}},\"signature\":{}}}")]
    public void FailureOf_ASignedEntryThatIsNoRecordOfASignature_Fails(string body)
    {
        using var certificate = fulcio.Issue(signer);

        Assert.AreEqual(Unproven, Failure(Bundle(certificate) with { LogEntries = [Logged(Encoding.UTF8.GetBytes(body))] }));
    }

    [TestMethod]
    [DataRow("bm90IGEgcGVt", DisplayName = "not PEM")]
    [DataRow("LS0tLS1CRUdJTiBDRVJUSUZJQ0FURS0tLS0tCkFBQUEKLS0tLS1FTkQgQ0VSVElGSUNBVEUtLS0tLQo=", DisplayName = "PEM of no certificate")]
    public void FailureOf_ASignedEntryWhoseKeyIsNoCertificate_Fails(string publicKey)
    {
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);
        var body = $$$$$"""{"apiVersion":"0.0.1","kind":"hashedrekord","spec":{"data":{"hash":{"algorithm":"sha256","value":"{{{{{Convert.ToHexString(SHA256.HashData(Artifact))}}}}}"}},"signature":{"content":"{{{{{Convert.ToBase64String(bundle.Signature)}}}}}","publicKey":{"content":"{{{{{publicKey}}}}}"}}}}""";

        Assert.AreEqual(Unproven, Failure(bundle with { LogEntries = [Logged(Encoding.UTF8.GetBytes(body))] }));
    }

    [TestMethod]
    public void FailureOf_ALogThatIsNotTrustedThen_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        using SigstoreFixture other = new();
        var bundle = Bundle(certificate);
        var time = bundle.LogEntries.Single().IntegratedTime;
        var log = fulcio.TrustedRoot.TransparencyLogs.Single();

        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith()));
        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith(other.TrustedRoot.TransparencyLogs.Single())));
        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith(log with { PublicKey = other.LogPublicKey })), "the right log ID with another key");
        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith(log with { PublicKey = [1, 2, 3] })), "a key that is not ECDSA");
        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith(log with { ValidFor = new(time.AddSeconds(1), DateTimeOffset.MaxValue) })), "a key used only later");
        Assert.AreEqual(Unproven, Failure(bundle, TrustedRootWith(log with { ValidFor = new(DateTimeOffset.MinValue, time.AddSeconds(-1)) })), "a key retired earlier");
        Assert.IsNull(Failure(bundle, TrustedRootWith(log with { ValidFor = new(time, time) })), "both ends are included");
    }

    [TestMethod]
    public void FailureOf_AFirstEntryWithoutItsZeroLogIndex_Verifies_Proto3Json()
    {
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);
        var body = bundle.LogEntries.Single().CanonicalizedBody;
        TransparencyLogEntry first = new(fulcio.LogId, 0, SigstoreFixture.IssuedAt.AddMinutes(5), body, fulcio.SignEntryTimestamp(body, "1790856300", "0"), fulcio.ProofOf(body));

        Assert.IsNull(Failure(bundle with { LogEntries = [first] }));
    }

    [TestMethod]
    public void FailureOf_AnRfc3161TimestampWithoutASignedEntryTimestamp_VerifiesOnlyInTheCertificatesLifetime()
    {
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate) with { LogEntries = [] };
        var trusted = fulcio.TrustedRoot with { TransparencyLogs = [], TimestampAuthorities = [authority.Trusted] };

        Assert.IsNull(Failure(bundle with { TimestampResponses = [authority.Respond(bundle.Signature)] }, trusted));
        StringAssert.Contains(Failure(bundle with { TimestampResponses = [authority.Respond(bundle.Signature, new() { Time = SigstoreFixture.IssuedAt.AddDays(400) })] }, trusted), "when it was signed");
        Assert.AreEqual(Unproven, Failure(bundle with { TimestampResponses = [authority.Respond(bundle.Signature)] }), "no trusted authority");
    }

    [TestMethod]
    public void FailureOf_ATimestampThatDoesNotVerifyBesideASignedEntryTimestamp_FailsWhenTheTrustedRootListsAnAuthority_SigstoreClientSpec4_2_1()
    {
        const string unverified = "the bundle's RFC 3161 timestamp is not one a trusted authority made over its signature";
        using TimestampAuthorityFixture unknown = new();
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);
        var trusted = fulcio.TrustedRoot with { TimestampAuthorities = [authority.Trusted] };
        var good = authority.Respond(bundle.Signature);

        Assert.IsNull(Failure(bundle with { TimestampResponses = [good] }, trusted));
        Assert.AreEqual(unverified, Failure(bundle with { TimestampResponses = [unknown.Respond(bundle.Signature, new() { WithCertificates = true })] }, trusted), "an unknown authority");
        Assert.AreEqual(unverified, Failure(bundle with { TimestampResponses = [good, authority.Respond([1])] }, trusted), "over another signature, after a good one");
        Assert.AreEqual(unverified, Failure(bundle with { TimestampResponses = [[1, 2, 3]] }, trusted), "no timestamp at all");
        Assert.IsNull(Failure(bundle with { TimestampResponses = [unknown.Respond(bundle.Signature)] }), "a trusted root without an authority uses no timestamps");
    }

    [TestMethod]
    public void FailureOf_OneAuthenticatedTimeOutsideTheCertificatesLifetime_FailsWhateverTheOther()
    {
        using var certificate = fulcio.Issue(signer);
        var bundle = Bundle(certificate);
        var late = authority.Respond(bundle.Signature, new() { Time = SigstoreFixture.IssuedAt.AddDays(400) });

        StringAssert.Contains(Failure(bundle with { TimestampResponses = [late] }, fulcio.TrustedRoot with { TimestampAuthorities = [authority.Trusted] }), "chain");
    }

    [TestMethod]
    public void FailureOf_AFulcioRetiredBeforeTheSigning_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        var retired = fulcio.TrustedRoot with { CertificateAuthorities = [new([fulcio.Root], new(DateTimeOffset.MinValue, SigstoreFixture.IssuedAt))] };

        StringAssert.Contains(Failure(Bundle(certificate), retired), "chain");
    }

    private SigstoreBundle Bundle(X509Certificate2 certificate) =>
        SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact))))!;

    private TransparencyLogEntry Logged(byte[] body) =>
        new(fulcio.LogId, 1, SigstoreFixture.IssuedAt.AddMinutes(5), body, fulcio.SignEntryTimestamp(body, "1790856300", "1"), fulcio.ProofOf(body));

    private SigstoreTrustedRoot TrustedRootWith(params TransparencyLogKey[] logs) => fulcio.TrustedRoot with { TransparencyLogs = logs };

    private string? Failure(SigstoreBundle bundle, SigstoreTrustedRoot? trustedRoot = null) =>
        SigstoreVerification.FailureOf(Artifact, bundle, trustedRoot ?? fulcio.TrustedRoot, SigstoreFixture.Email, null);
}

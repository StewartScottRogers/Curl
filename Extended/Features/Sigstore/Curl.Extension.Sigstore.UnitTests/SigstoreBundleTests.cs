using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class SigstoreBundleTests
{
    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    [TestMethod]
    public void Parse_AV03Bundle_ReadsTheCertificateDigestSignatureAndIntegratedTime_BundleSpecV03()
    {
        using SigstoreFixture fulcio = new();
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = fulcio.Issue(key);

        var bundle = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, [9, 8, 7])))!;

        CollectionAssert.AreEqual(certificate.RawData, bundle.Certificate);
        Assert.AreEqual("SHA2_256", bundle.DigestAlgorithm);
        CollectionAssert.AreEqual(SHA256.HashData(Artifact), bundle.Digest);
        CollectionAssert.AreEqual(new byte[] { 9, 8, 7 }, bundle.Signature);
        Assert.AreEqual(SigstoreFixture.IssuedAt.AddMinutes(5), bundle.LogEntries.Single().IntegratedTime);
        Assert.IsTrue(bundle.DigestMatches(Artifact));
        Assert.IsFalse(bundle.DigestMatches([1]));
    }

    [TestMethod]
    public void Parse_AV02BundleWithACertificateChainAndANumericTime_ReadsTheFirstCertificate_BundleSpecV02()
    {
        using SigstoreFixture fulcio = new();
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = fulcio.Issue(key);

        var bundle = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, [1], "v0.2", integratedTime: "1790856300")))!;

        CollectionAssert.AreEqual(certificate.RawData, bundle.Certificate);
        Assert.AreEqual(SigstoreFixture.IssuedAt.AddMinutes(5), bundle.LogEntries.Single().IntegratedTime);
    }

    [TestMethod]
    public void Parse_ARekorV2BundleWithATimestamp_LeavesAbsentPartsEmpty_Proto3Json()
    {
        const string json = "{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"logId\": {}}], \"timestampVerificationData\": {\"rfc3161Timestamps\": [{\"signedTimestamp\": \"AQI=\"}]}}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}";

        var bundle = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json))!;

        var entry = bundle.LogEntries.Single();
        Assert.IsEmpty(entry.LogId);
        Assert.IsEmpty(entry.CanonicalizedBody);
        Assert.IsEmpty(entry.SignedTimestamp);
        Assert.AreEqual((0L, DateTimeOffset.UnixEpoch), (entry.LogIndex, entry.IntegratedTime));
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, bundle.TimestampResponses.Single());
    }

    [TestMethod]
    [DataRow("+json;version=0.1", false)]
    [DataRow(".v0.1+json", false)]
    [DataRow("+json;version=0.2", true)]
    [DataRow(".v0.2+json", true)]
    [DataRow("+json;version=0.3", true)]
    [DataRow(".v0.3+json", true)]
    [DataRow("+json;version=99.9", null)]
    [DataRow("", null)]
    public void Parse_AKnownVersion_NeedsAnInclusionProofFromV02On_BundleSpecInclusionPromise(string version, bool? needsInclusionProof)
    {
        var json = $$"""{"mediaType": "application/vnd.dev.sigstore.bundle{{version}}", "verificationMaterial": {"certificate": {"rawBytes": "AA=="}, "tlogEntries": [{}]}, "messageSignature": {"messageDigest": {"algorithm": "SHA2_256", "digest": "AA=="}, "signature": "AA=="} }""";

        Assert.AreEqual(needsInclusionProof, SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json))?.NeedsInclusionProof);
    }

    [TestMethod]
    [DataRow("null", 0L, 0L, "")]
    [DataRow("{\"envelope\": null}", 0L, 0L, "")]
    [DataRow("{\"envelope\": \"note\"}, \"logIndex\": 5, \"treeSize\": \"9\"", 5L, 9L, "note")]
    public void Parse_AnInclusionProof_ReadsItsParts_Proto3Json(string checkpoint, long logIndex, long treeSize, string envelope)
    {
        var json = $$"""{"mediaType": "application/vnd.dev.sigstore.bundle.v0.3+json", "verificationMaterial": {"certificate": {"rawBytes": "AA=="}, "tlogEntries": [{"inclusionProof": {"rootHash": "AQ==", "hashes": ["Ag==", "Aw=="], "checkpoint": {{checkpoint}} } }] }, "messageSignature": {"messageDigest": {"algorithm": "SHA2_256", "digest": "AA=="}, "signature": "AA=="} }""";

        var proof = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json))!.LogEntries.Single().InclusionProof!;

        Assert.AreEqual((logIndex, treeSize, envelope), (proof.LogIndex, proof.TreeSize, proof.CheckpointEnvelope));
        CollectionAssert.AreEqual(new byte[] { 1 }, proof.RootHash);
        CollectionAssert.AreEqual(new byte[] { 2, 3 }, proof.Hashes.SelectMany(hash => hash).ToArray());
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("{\"mediaType\": \"application/json\"}")]
    [DataRow("{\"mediaType\": null}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\"}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": []}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": null, \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"integratedTime\": \"-1\"}]}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"integratedTime\": \"99999999999999999999\"}]}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"integratedTime\": 999999999999999}]}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"logIndex\": -1}]}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    [DataRow("{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"!!\"}, \"tlogEntries\": []}, \"messageSignature\": {\"messageDigest\": {\"algorithm\": \"SHA2_256\", \"digest\": \"AA==\"}, \"signature\": \"AA==\"}}")]
    public void Parse_NotABundleWithAMessageSignature_GivesNone(string json)
    {
        Assert.IsNull(SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json)));
    }

    [TestMethod]
    public void Parse_ADsseEnvelopeBundle_GivesNone()
    {
        const string json = "{\"mediaType\": \"application/vnd.dev.sigstore.bundle.v0.3+json\", \"verificationMaterial\": {\"certificate\": {\"rawBytes\": \"AA==\"}, \"tlogEntries\": [{\"integratedTime\": \"1\"}]}, \"dsseEnvelope\": {}}";

        Assert.IsNull(SigstoreBundle.Parse(Encoding.UTF8.GetBytes(json)));
    }
}

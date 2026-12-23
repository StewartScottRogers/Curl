using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>A bundle passes only when a trusted log is shown to hold its signature (ADR-1758).</summary>
[TestClass]
public sealed class TransparencyLogEntryVerificationTests
{
    private const string Prefix = "the bundle's transparency log entry does not verify: ";
    private const string WrongProof = Prefix + "its inclusion proof does not lead to its root hash";
    private const string UnsignedCheckpoint = Prefix + "its checkpoint is not signed by the log";
    private const string OtherTree = Prefix + "its checkpoint does not state the log's name and the inclusion proof's tree";
    private const string NoProof = Prefix + "it has no inclusion proof with a checkpoint";
    private const string UnsignedTimestamp = Prefix + "its signed entry timestamp is not by a trusted log";

    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    private readonly SigstoreFixture fulcio = new();

    private readonly TimestampAuthorityFixture authority = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private readonly X509Certificate2 certificate;

    private readonly SigstoreBundle bundle;

    public TransparencyLogEntryVerificationTests()
    {
        certificate = fulcio.Issue(signer);
        bundle = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact))))!;
    }

    private TransparencyLogEntry Entry => bundle.LogEntries.Single();

    private MerkleInclusionProof Proof => Entry.InclusionProof!;

    private SigstoreTrustedRoot TrustedRoot => fulcio.TrustedRoot with { TimestampAuthorities = [authority.Trusted] };

    [TestCleanup]
    public void CleanUp()
    {
        certificate.Dispose();
        fulcio.Dispose();
        authority.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    public void FailureOf_AProofThatDoesNotLeadToTheRoot_Fails()
    {
        Assert.IsNull(FailureWith(Proof));
        Assert.AreEqual(WrongProof, FailureWith(Proof with { LogIndex = 0 }), "another index");
        Assert.AreEqual(WrongProof, FailureWith(Proof with { TreeSize = 4 }), "another tree size");
        Assert.AreEqual(WrongProof, FailureWith(Proof with { Hashes = [] }), "no path");
        Assert.AreEqual(WrongProof, FailureWith(Proof with { Hashes = [SHA256.HashData(Proof.Hashes[0])] }), "a changed path");
        Assert.AreEqual(WrongProof, FailureWith(Proof with { RootHash = SHA256.HashData(Proof.RootHash) }), "another root");
    }

    [TestMethod]
    public void FailureOf_ACheckpointTheLogDidNotSign_Fails()
    {
        using SigstoreFixture otherLog = new();
        var envelope = Proof.CheckpointEnvelope;

        Assert.AreEqual(UnsignedCheckpoint, FailureWith(Proof with { CheckpointEnvelope = otherLog.Checkpoint(Proof.RootHash) }), "another key");
        Assert.AreEqual(UnsignedCheckpoint, FailureWith(Proof with { CheckpointEnvelope = fulcio.Checkpoint(Proof.RootHash, keyName: "other.example.com") }), "another key name");
        Assert.AreEqual(UnsignedCheckpoint, FailureWith(Proof with { CheckpointEnvelope = envelope.Replace("Timestamp: 1", "Timestamp: 2", StringComparison.Ordinal) }), "a changed text");
        Assert.AreEqual(UnsignedCheckpoint, FailureWith(Proof with { CheckpointEnvelope = "not a signed note" }), "no note");
        Assert.AreEqual(UnsignedCheckpoint, Failure(bundle, TrustedRoot with { TransparencyLogs = [fulcio.TrustedRoot.TransparencyLogs[0] with { Name = string.Empty }] }), "a trusted root that names no log");
    }

    [TestMethod]
    public void FailureOf_ASignedCheckpointOfAnotherTreeOrLog_Fails()
    {
        Assert.AreEqual(OtherTree, FailureWith(Proof with { CheckpointEnvelope = fulcio.Checkpoint(Proof.RootHash, size: "3") }), "another size");
        Assert.AreEqual(OtherTree, FailureWith(Proof with { CheckpointEnvelope = fulcio.Checkpoint(SHA256.HashData(Proof.RootHash)) }), "another root");
        Assert.AreEqual(OtherTree, FailureWith(Proof with { CheckpointEnvelope = fulcio.Checkpoint(Proof.RootHash, size: "02") }), "no checkpoint text");
        Assert.AreEqual(OtherTree, FailureWith(Proof with { CheckpointEnvelope = fulcio.Checkpoint(Proof.RootHash, origin: "other.example.com") }), "another log's name");
    }

    [TestMethod]
    public void FailureOf_NoInclusionProofOrCheckpoint_FailsExceptInAV01BundleWithASignedEntryTimestamp()
    {
        var withoutProof = bundle with { LogEntries = [Entry with { InclusionProof = null }] };
        var withoutCheckpoint = bundle with { LogEntries = [Entry with { InclusionProof = Proof with { CheckpointEnvelope = string.Empty } }] };

        Assert.AreEqual(NoProof, Failure(withoutProof));
        Assert.AreEqual(NoProof, Failure(withoutCheckpoint));
        Assert.IsNull(Failure(withoutProof with { NeedsInclusionProof = false }));
        Assert.IsNull(Failure(withoutCheckpoint with { NeedsInclusionProof = false }));
    }

    [TestMethod]
    public void FailureOf_AWrongProofOrCheckpointInAV01Bundle_FailsAllTheSame()
    {
        var v01 = bundle with { NeedsInclusionProof = false };

        Assert.IsNull(Failure(v01));
        Assert.AreEqual(WrongProof, Failure(v01 with { LogEntries = [Entry with { InclusionProof = Proof with { LogIndex = 0, CheckpointEnvelope = string.Empty } }] }));
        Assert.AreEqual(UnsignedCheckpoint, Failure(v01 with { LogEntries = [Entry with { InclusionProof = Proof with { CheckpointEnvelope = "x" } }] }));
    }

    [TestMethod]
    public void FailureOf_ASignedEntryTimestampThatIsWrongOrMissingWhereRequired_FailsDespiteAnRfc3161Timestamp()
    {
        var timed = Timed(bundle);

        Assert.IsNull(Failure(timed with { LogEntries = [Entry with { SignedTimestamp = [] }] }), "a v0.3 entry needs none");
        Assert.AreEqual(UnsignedTimestamp, Failure(timed with { LogEntries = [Entry with { SignedTimestamp = [1] }] }), "a wrong one is refused");
        Assert.AreEqual(UnsignedTimestamp, Failure(timed with { NeedsInclusionProof = false, LogEntries = [Entry with { SignedTimestamp = [] }] }), "a v0.1 entry needs one");
    }

    [TestMethod]
    public void FailureOf_NoLogEntry_FailsWhenTheTrustedRootHasALog()
    {
        var withoutEntry = Timed(bundle) with { LogEntries = [] };

        Assert.AreEqual("the bundle has no transparency log entry", Failure(withoutEntry));
        Assert.IsNull(Failure(withoutEntry, TrustedRoot with { TransparencyLogs = [] }));
    }

    [TestMethod]
    public void FailureOf_AnyEntryThatDoesNotVerify_FailsWhateverTheOthers()
    {
        Assert.AreEqual(WrongProof, Failure(bundle with { LogEntries = [Entry, Entry with { InclusionProof = Proof with { Hashes = [] } }] }));
    }

    [TestMethod]
    public void FailureOf_AGoodProofOfAnotherSignaturesEntry_Fails()
    {
        var other = SigstoreFixture.HashedRekordVersion2(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact));

        Assert.AreEqual(Prefix + "it is not for the bundle's signature", Failure(Timed(bundle) with { LogEntries = [Version2Entry(other)] }));
    }

    [TestMethod]
    public void FailureOf_ARekorV2Entry_VerifiesOnlyForTheBundlesDigestSignatureAndCertificate()
    {
        using var otherCertificate = fulcio.Issue(signer);
        var signature = bundle.Signature;

        Assert.IsNull(Failure(WithVersion2Entry(SigstoreFixture.HashedRekordVersion2(certificate, Artifact, signature))));
        StringAssert.Contains(Failure(WithVersion2Entry(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(SigstoreFixture.HashedRekordVersion2(certificate, Artifact, signature)).Replace("SHA2_256\",\"digest", "SHA2_384\",\"digest", StringComparison.Ordinal)))), "not for the bundle's signature");
        StringAssert.Contains(Failure(WithVersion2Entry(SigstoreFixture.HashedRekordVersion2(certificate, [1], signature))), "not for the bundle's signature");
        StringAssert.Contains(Failure(WithVersion2Entry(SigstoreFixture.HashedRekordVersion2(otherCertificate, Artifact, signature))), "not for the bundle's signature");
    }

    [TestMethod]
    public void FailureOf_ALogKeyNotInUseWhenSigned_FailsOnTheCheckpoint()
    {
        var version2 = WithVersion2Entry(SigstoreFixture.HashedRekordVersion2(certificate, Artifact, bundle.Signature));
        var retired = fulcio.TrustedRoot.TransparencyLogs[0] with { ValidFor = new(DateTimeOffset.MinValue, SigstoreFixture.IssuedAt) };

        Assert.AreEqual(UnsignedCheckpoint, Failure(version2, TrustedRoot with { TransparencyLogs = [retired] }));
    }

    [TestMethod]
    public void FailureOf_ALogIdThatNamesAnotherTrustedLog_Fails()
    {
        using SigstoreFixture other = new();
        var version2 = Version2Entry(SigstoreFixture.HashedRekordVersion2(certificate, Artifact, bundle.Signature)) with { LogId = other.LogId };

        Assert.AreEqual(UnsignedCheckpoint, Failure(Timed(bundle) with { LogEntries = [version2] }, TrustedRoot with { TransparencyLogs = [fulcio.TrustedRoot.TransparencyLogs[0], other.TrustedRoot.TransparencyLogs[0]] }));
    }

    private SigstoreBundle Timed(SigstoreBundle untimed) => untimed with { TimestampResponses = [authority.Respond(untimed.Signature)] };

    private SigstoreBundle WithVersion2Entry(byte[] body) => Timed(bundle) with { LogEntries = [Version2Entry(body)] };

    private TransparencyLogEntry Version2Entry(byte[] body) => new(fulcio.LogId, 1, DateTimeOffset.UnixEpoch, body, [], fulcio.ProofOf(body));

    private string? FailureWith(MerkleInclusionProof proof) => Failure(bundle with { LogEntries = [Entry with { InclusionProof = proof }] });

    private string? Failure(SigstoreBundle judged, SigstoreTrustedRoot? trustedRoot = null) =>
        SigstoreVerification.FailureOf(Artifact, judged, trustedRoot ?? TrustedRoot, SigstoreFixture.Email, null);
}

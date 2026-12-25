using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>Bundles whose signature is over a DSSE envelope with an in-toto statement (ADR-1759).</summary>
[TestClass]
public sealed class DsseEnvelopeTests
{
    private const string InToto = "application/vnd.in-toto+json";
    private const string NoStatement = "the bundle's DSSE envelope does not hold an in-toto statement";
    private const string OtherSubject = "the bundle's in-toto statement does not name the download's SHA-2 digest";
    private const string OtherEntry = "the bundle's transparency log entry does not verify: it is not for the bundle's signature";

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
    public void SignedBytesFor_TheProtocolsExample_IsItsPreAuthenticationEncoding()
    {
        DsseEnvelope envelope = new("http://example.com/HelloWorld", "hello world"u8.ToArray(), []);

        Assert.AreEqual("DSSEv1 29 http://example.com/HelloWorld 11 hello world", Encoding.UTF8.GetString(envelope.SignedBytesFor(Artifact)));
    }

    [TestMethod]
    public void SignedBytesFor_ATypeAndPayloadOutsideAscii_CountsBytes()
    {
        DsseEnvelope envelope = new("\u00e9", "\u00e9\u00e9"u8.ToArray(), []);

        Assert.AreEqual("DSSEv1 2 \u00e9 4 \u00e9\u00e9", Encoding.UTF8.GetString(envelope.SignedBytesFor(Artifact)));
    }

    [TestMethod]
    [DataRow("sha256", "https://in-toto.io/Statement/v1")]
    [DataRow("sha384", "https://in-toto.io/Statement/v1")]
    [DataRow("sha512", "https://in-toto.io/Statement/v0.1")]
    public void MismatchWith_AStatementNamingTheArtifactAmongItsSubjects_IsNone(string algorithm, string type)
    {
        var digest = Convert.ToHexStringLower(CryptographicOperations.HashData(new HashAlgorithmName(algorithm.ToUpperInvariant()), Artifact));
        var statement = $$"""{"_type":"{{type}}","subject":[{"name":"other","digest":{"gitCommit":"not hexadecimal","sha256":"00"} },{"digest":{"{{algorithm}}":"{{digest}}"} }]}""";

        Assert.IsNull(Envelope(statement).MismatchWith(Artifact));
        Assert.AreEqual(OtherSubject, Envelope(statement).MismatchWith([1]));
    }

    [TestMethod]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[]}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[{\"digest\":{}}]}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[{\"digest\":{\"sha256\":null}}]}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[{\"digest\":{\"sha1\":\"2b0fdea1c9a4be2b2f6ea6e6f2b6f5a7f7b4d9a0\"}}]}")]
    public void MismatchWith_NoSubjectWithASha2Digest_NamesTheSubject(string statement)
    {
        Assert.AreEqual(OtherSubject, Envelope(statement).MismatchWith(Artifact));
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("[]")]
    [DataRow("{\"subject\":[]}")]
    [DataRow("{\"_type\":\"https://example.com/other\",\"subject\":[]}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\"}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[{}]}")]
    [DataRow("{\"_type\":\"https://in-toto.io/Statement/v1\",\"subject\":[{\"digest\":{\"sha256\":\"zz\"}}]}")]
    public void MismatchWith_APayloadThatIsNoInTotoStatement_SaysSo(string payload)
    {
        Assert.AreEqual(NoStatement, Envelope(payload).MismatchWith(Artifact));
    }

    [TestMethod]
    public void MismatchWith_AnotherPayloadType_SaysSo_SigstoreClientSpec4_5()
    {
        Assert.AreEqual(NoStatement, (Envelope(Statement()) with { PayloadType = "application/json" }).MismatchWith(Artifact));
    }

    [TestMethod]
    [DataRow("dsse")]
    [DataRow("intoto")]
    [DataRow("hashedrekord")]
    public void FailureOf_ASignedEnvelope_VerifiesOnlyWithTheLogEntryOfThatEnvelope(string kind)
    {
        using var certificate = fulcio.Issue(signer);
        using var otherCertificate = fulcio.Issue(signer);
        var envelope = Signed(Statement(), signer);
        var otherEnvelope = Signed(Statement() + " ", signer);

        Assert.IsNull(Failure(Bundle(envelope, certificate, Body(kind, envelope, certificate))));
        Assert.AreEqual(OtherEntry, Failure(Bundle(envelope, certificate, Body(kind, envelope with { Payload = otherEnvelope.Payload }, certificate))), "another payload");
        Assert.AreEqual(OtherEntry, Failure(Bundle(envelope, certificate, Body(kind, envelope with { Signature = otherEnvelope.Signature }, certificate))), "another signature");
        Assert.AreEqual(OtherEntry, Failure(Bundle(envelope, certificate, Body(kind, envelope, otherCertificate))), "another certificate");
    }

    [TestMethod]
    public void FailureOf_AnEnvelopeSignedByAnotherKeyOrOverTheBarePayload_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var byAnotherKey = Signed(Statement(), otherKey);
        var overThePayload = byAnotherKey with { Signature = SigstoreFixture.Sign(signer, byAnotherKey.Payload) };

        Assert.AreEqual("the bundle's signature does not verify with its certificate's key", Failure(Bundle(byAnotherKey, certificate, Body("dsse", byAnotherKey, certificate))));
        Assert.AreEqual("the bundle's signature does not verify with its certificate's key", Failure(Bundle(overThePayload, certificate, Body("dsse", overThePayload, certificate))));
    }

    [TestMethod]
    public void FailureOf_AMessageSignatureWithTheLogEntryOfAnEnvelope_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        MessageSignature message = new("SHA2_256", SHA256.HashData(Artifact), SigstoreFixture.Sign(signer, Artifact));
        DsseEnvelope sameBytes = new(InToto, Artifact, message.Signature);

        Assert.AreEqual(OtherEntry, Failure(Bundle(message, certificate, Body("dsse", sameBytes, certificate))));
    }

    [TestMethod]
    public void FailureOf_ALogEntryWithTwoSignatures_Fails()
    {
        using var certificate = fulcio.Issue(signer);
        var envelope = Signed(Statement(), signer);
        var body = Encoding.UTF8.GetString(Body("dsse", envelope, certificate)).Replace("\"signatures\":[", "\"signatures\":[{},", StringComparison.Ordinal);

        Assert.AreEqual(OtherEntry, Failure(Bundle(envelope, certificate, Encoding.UTF8.GetBytes(body))));
    }

    private static string Statement() =>
        $$"""{"_type":"https://in-toto.io/Statement/v1","subject":[{"name":"a","digest":{"sha256":"{{Convert.ToHexStringLower(SHA256.HashData(Artifact))}}"} }],"predicateType":"https://slsa.dev/provenance/v1"}""";

    private static DsseEnvelope Envelope(string payload) => new(InToto, Encoding.UTF8.GetBytes(payload), []);

    private static DsseEnvelope Signed(string payload, ECDsa key)
    {
        var envelope = Envelope(payload);
        return envelope with { Signature = SigstoreFixture.Sign(key, envelope.SignedBytesFor(Artifact).ToArray()) };
    }

    // The bodies Rekor stores for an envelope: dsse 0.0.1 and intoto 0.0.2 in version 1, hashedrekord 0.0.2 in version 2.
    private static byte[] Body(string kind, DsseEnvelope envelope, X509Certificate2 certificate)
    {
        var pem = Convert.ToBase64String(Encoding.ASCII.GetBytes(certificate.ExportCertificatePem()));
        var payloadHash = $$"""{"algorithm":"sha256","value":"{{Convert.ToHexStringLower(SHA256.HashData(envelope.Payload))}}"}""";
        var signature = Convert.ToBase64String(envelope.Signature);
        return kind switch
        {
            "dsse" => Encoding.UTF8.GetBytes($$"""{"apiVersion":"0.0.1","kind":"dsse","spec":{"payloadHash":{{payloadHash}},"signatures":[{"signature":"{{signature}}","verifier":"{{pem}}"}]} }"""),
            "intoto" => Encoding.UTF8.GetBytes($$"""{"apiVersion":"0.0.2","kind":"intoto","spec":{"content":{"envelope":{"signatures":[{"publicKey":"{{pem}}","sig":"{{Convert.ToBase64String(Encoding.ASCII.GetBytes(signature))}}"}]},"payloadHash":{{payloadHash}} } } }"""),
            _ => SigstoreFixture.HashedRekordVersion2(certificate, envelope.SignedBytesFor(Artifact).ToArray(), envelope.Signature),
        };
    }

    private SigstoreBundle Bundle(SignedContent content, X509Certificate2 certificate, byte[] body) =>
        new(true, [certificate.RawData], content, [new(fulcio.LogId, 1, DateTimeOffset.UnixEpoch, body, [], fulcio.ProofOf(body))], [authority.Respond(content.Signature)]);

    private string? Failure(SigstoreBundle bundle) =>
        SigstoreVerification.FailureOf(Artifact, bundle, fulcio.TrustedRoot with { TimestampAuthorities = [authority.Trusted] }, SigstoreFixture.Email, null);
}

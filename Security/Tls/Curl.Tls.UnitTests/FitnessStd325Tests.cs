using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Testing;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// Checks that <see cref="OcspStapleVerifier" /> judges a staple only against the certificate whose key
/// signed the leaf: a self-signed look-alike that carries the real intermediate's subject but another
/// key, sent by the server before the real intermediate or in its place, cannot vouch for a "good"
/// staple it signed itself, while a genuine staple from the real intermediate still passes (STD-325).
/// </summary>
[TestClass]
public sealed class FitnessStd325Tests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true, true, DisplayName = "look-alike then real intermediate, forger's certificate in the response")]
    [DataRow(true, false, DisplayName = "look-alike then real intermediate, responder named by key hash only")]
    [DataRow(false, true, DisplayName = "look-alike alone, forger's certificate in the response")]
    [DataRow(false, false, DisplayName = "look-alike alone, responder named by key hash only")]
    public void Verify_StapleForgedByLookAlikeIssuer_IsNeverGood(bool realIntermediateSent, bool forgerCertificateInResponse)
    {
        using Pki pki = new();
        byte[] forged = (new OcspResponseBuilder(pki.Leaf.RawData, pki.LookAlike.RawData, Now)
        {
            Signer = OcspResponseBuilder.EcdsaSigner(pki.LookAlikeKey),
            ResponderKeyHash = SHA1.HashData(pki.LookAlike.PublicKey.EncodedKeyValue.RawData),
            Certificates = forgerCertificateInResponse ? [pki.LookAlike.RawData] : [],
        }).Build();
        IReadOnlyList<byte[]> presented = realIntermediateSent
            ? [pki.Leaf.RawData, pki.LookAlike.RawData, pki.Intermediate.RawData]
            : [pki.Leaf.RawData, pki.LookAlike.RawData];
        Diagnostics.Arrange("real intermediate sent", realIntermediateSent);
        Diagnostics.Arrange("forger's certificate in the response", forgerCertificateInResponse);

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(forged, presented, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(forged, presented, Now).Status;

        Diagnostics.Assert("Schannel status is not Good", "not Good", schannel.ToString());
        Diagnostics.Assert("--cert-status status is not Good", "not Good", certStatus.ToString());
        Assert.AreNotEqual(OcspStapleStatus.Good, schannel);
        Assert.AreNotEqual(OcspStapleStatus.Good, certStatus);
    }

    [TestMethod]
    public void Verify_GenuineStapleWithLookAlikeSentFirst_IsGood()
    {
        using Pki pki = new();
        byte[] genuine = (new OcspResponseBuilder(pki.Leaf.RawData, pki.Intermediate.RawData, Now)
        {
            Signer = OcspResponseBuilder.EcdsaSigner(pki.IntermediateKey),
            ResponderName = pki.Intermediate.SubjectName.RawData,
        }).Build();
        IReadOnlyList<byte[]> presented = [pki.Leaf.RawData, pki.LookAlike.RawData, pki.Intermediate.RawData];

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(genuine, presented, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(genuine, presented, Now).Status;

        Diagnostics.Assert("Schannel status", OcspStapleStatus.Good, schannel);
        Diagnostics.Assert("--cert-status status", OcspStapleStatus.Good, certStatus);
        Assert.AreEqual(OcspStapleStatus.Good, schannel);
        Assert.AreEqual(OcspStapleStatus.Good, certStatus);
    }

    [TestMethod]
    public void Verify_OnlyLookAlikeSentForGenuineStaple_FindsNoIssuer()
    {
        using Pki pki = new();
        byte[] genuine = (new OcspResponseBuilder(pki.Leaf.RawData, pki.Intermediate.RawData, Now)
        {
            Signer = OcspResponseBuilder.EcdsaSigner(pki.IntermediateKey),
            ResponderName = pki.Intermediate.SubjectName.RawData,
        }).Build();

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(genuine, [pki.Leaf.RawData, pki.LookAlike.RawData], Now).Status;

        Diagnostics.Assert("status", OcspStapleStatus.IssuerNotFound, status);
        Assert.AreEqual(OcspStapleStatus.IssuerNotFound, status);
    }

    /// <summary>A root, an intermediate it issued, a leaf the intermediate issued, and a self-signed look-alike of the intermediate with its own key.</summary>
    private sealed class Pki : IDisposable
    {
        private const string IntermediateName = "CN=STD-325 Intermediate, O=Curl Tests";

        public Pki()
        {
            DateTimeOffset notBefore = Now.AddDays(-1);
            DateTimeOffset notAfter = Now.AddDays(30);
            X509CertificateRequest rootRequest = new("CN=STD-325 Root", RootKey, HashAlgorithmName.SHA256);
            rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            Root = rootRequest.CreateSelfSigned(notBefore, notAfter);

            X509CertificateRequest intermediateRequest = new(IntermediateName, IntermediateKey, HashAlgorithmName.SHA256);
            intermediateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            Intermediate = intermediateRequest.Create(Root.SubjectName, X509SignatureGenerator.CreateForECDsa(RootKey), notBefore, notAfter, [0x10]);

            X509CertificateRequest lookAlikeRequest = new(IntermediateName, LookAlikeKey, HashAlgorithmName.SHA256);
            lookAlikeRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            LookAlike = lookAlikeRequest.CreateSelfSigned(notBefore, notAfter);

            X509CertificateRequest leafRequest = new("CN=localhost", LeafKey, HashAlgorithmName.SHA256);
            Leaf = leafRequest.Create(Intermediate.SubjectName, X509SignatureGenerator.CreateForECDsa(IntermediateKey), notBefore, notAfter, [0x20, 0x21]);
        }

        public ECDsa RootKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public ECDsa IntermediateKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public ECDsa LookAlikeKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public ECDsa LeafKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public X509Certificate2 Root { get; }

        public X509Certificate2 Intermediate { get; }

        public X509Certificate2 LookAlike { get; }

        public X509Certificate2 Leaf { get; }

        public void Dispose()
        {
            Root.Dispose();
            Intermediate.Dispose();
            LookAlike.Dispose();
            Leaf.Dispose();
            RootKey.Dispose();
            IntermediateKey.Dispose();
            LookAlikeKey.Dispose();
            LeafKey.Dispose();
        }
    }
}

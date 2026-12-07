using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Testing;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// STD-341 (ADR-1559): curl 8.23.0's Schannel build takes a "good" staple signed by an <c>id-kp-OCSPSigning</c>
/// responder that the <c>--cacert</c> root issued, not the leaf's intermediate, when that responder chains to a
/// trust anchor; <see cref="OcspStapleVerifier.VerifyForSchannelRevocationCheck" /> asks the caller's chain
/// builder about such a responder. <c>--cert-status</c> (<see cref="OcspStapleVerifier.Verify" />), a responder
/// without the OCSP signing usage, an expired one, and one the intermediate itself issued with a CRL
/// distribution point and no <c>id-pkix-ocsp-nocheck</c> (ADR-1488) are still refused.
/// </summary>
[TestClass]
public sealed class FitnessStd341Tests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_RootDelegatedResponderTheChainBuilderTrusts_IsGood()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Root, pki.RootKey, ocspSigning: true);
        byte[] staple = pki.StapleSignedBy(responder);
        byte[]? askedAbout = null;
        IReadOnlyList<byte[]>? carried = null;

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(staple, pki.Sent, Now, (signer, certificates) =>
        {
            askedAbout = signer;
            carried = certificates;
            return true;
        }).Status;

        Diagnostics.Assert("status", OcspStapleStatus.Good, status);
        Assert.AreEqual(OcspStapleStatus.Good, status);
        CollectionAssert.AreEqual(responder.RawData, askedAbout);
        Assert.AreEqual(1, carried!.Count);
        CollectionAssert.AreEqual(responder.RawData, carried[0]);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_RootDelegatedResponderTheChainBuilderRefuses_IsNotAuthorised()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Root, pki.RootKey, ocspSigning: true);

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(pki.StapleSignedBy(responder), pki.Sent, Now, (_, _) => false).Status;

        Diagnostics.Assert("status", OcspStapleStatus.ResponderNotAuthorised, status);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, status);
    }

    [TestMethod]
    public void Verify_RootDelegatedResponder_IsNotAuthorisedWithoutAChainBuilder()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Root, pki.RootKey, ocspSigning: true);
        byte[] staple = pki.StapleSignedBy(responder);

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(staple, pki.Sent, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(staple, pki.Sent, Now).Status;

        Diagnostics.Assert("Schannel status without a chain builder", OcspStapleStatus.ResponderNotAuthorised, schannel);
        Diagnostics.Assert("--cert-status status", OcspStapleStatus.ResponderNotAuthorised, certStatus);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, schannel);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, certStatus);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_RootIssuedResponderWithoutOcspSigning_IsNotAuthorised()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Root, pki.RootKey, ocspSigning: false);

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(pki.StapleSignedBy(responder), pki.Sent, Now, NeverAsked).Status;

        Diagnostics.Assert("status", OcspStapleStatus.ResponderNotAuthorised, status);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, status);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_ExpiredRootDelegatedResponder_IsNotAuthorised()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Root, pki.RootKey, ocspSigning: true, notAfter: Now.AddDays(-1));

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(pki.StapleSignedBy(responder), pki.Sent, Now, NeverAsked).Status;

        Diagnostics.Assert("status", OcspStapleStatus.ResponderNotAuthorised, status);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, status);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_IntermediateDelegatedResponderNeedingItsOwnCheck_IsNotAuthorisedWhateverTheChainBuilder()
    {
        using Pki pki = new();
        using X509Certificate2 responder = pki.Responder(pki.Intermediate, pki.IntermediateKey, ocspSigning: true, crlDistributionPoint: true);

        OcspStapleStatus status = OcspStapleVerifier.VerifyForSchannelRevocationCheck(pki.StapleSignedBy(responder), pki.Sent, Now, NeverAsked).Status;

        Diagnostics.Assert("status", OcspStapleStatus.ResponderNotAuthorised, status);
        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, status);
    }

    private static bool NeverAsked(byte[] responder, IReadOnlyList<byte[]> certificates) =>
        throw new AssertFailedException("the chain builder was asked about a responder the rules had already refused");

    /// <summary>A root, an intermediate it issued, a leaf the intermediate issued, and responders made on demand; the server sends the leaf and the intermediate.</summary>
    private sealed class Pki : IDisposable
    {
        private readonly ECDsa _responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        private readonly ECDsa _leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public Pki()
        {
            DateTimeOffset notBefore = Now.AddDays(-10);
            DateTimeOffset notAfter = Now.AddDays(30);
            Root = Authority("CN=STD-341 Root", RootKey).CreateSelfSigned(notBefore, notAfter);
            Intermediate = Authority("CN=STD-341 intOK", IntermediateKey).Create(Root.SubjectName, X509SignatureGenerator.CreateForECDsa(RootKey), notBefore, notAfter, [0x10]);
            X509CertificateRequest leafRequest = new("CN=localhost", _leafKey, HashAlgorithmName.SHA256);
            Leaf = leafRequest.Create(Intermediate.SubjectName, X509SignatureGenerator.CreateForECDsa(IntermediateKey), notBefore, notAfter, [0x20]);
        }

        public ECDsa RootKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public ECDsa IntermediateKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public X509Certificate2 Root { get; }

        public X509Certificate2 Intermediate { get; }

        public X509Certificate2 Leaf { get; }

        public IReadOnlyList<byte[]> Sent => [Leaf.RawData, Intermediate.RawData];

        public X509Certificate2 Responder(X509Certificate2 issuer, ECDsa issuerKey, bool ocspSigning, DateTimeOffset? notAfter = null, bool crlDistributionPoint = false)
        {
            X509CertificateRequest request = new("CN=STD-341 responder", _responderKey, HashAlgorithmName.SHA256);
            if (ocspSigning)
            {
                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
            }

            if (crlDistributionPoint)
            {
                request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension(["http://127.0.0.1:9/responder.crl"]));
            }

            return request.Create(issuer.SubjectName, X509SignatureGenerator.CreateForECDsa(issuerKey), Now.AddDays(-5), notAfter ?? Now.AddDays(10), [0x30]);
        }

        // "good" for the leaf, its CertID naming the intermediate, signed by the responder, which the response carries.
        public byte[] StapleSignedBy(X509Certificate2 responder) => new OcspResponseBuilder(Leaf.RawData, Intermediate.RawData, Now)
        {
            Signer = OcspResponseBuilder.EcdsaSigner(_responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }.Build();

        public void Dispose()
        {
            Root.Dispose();
            Intermediate.Dispose();
            Leaf.Dispose();
            RootKey.Dispose();
            IntermediateKey.Dispose();
            _responderKey.Dispose();
            _leafKey.Dispose();
        }

        private static X509CertificateRequest Authority(string subject, ECDsa key)
        {
            X509CertificateRequest request = new(subject, key, HashAlgorithmName.SHA256);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            return request;
        }
    }
}

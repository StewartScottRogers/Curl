using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Testing;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// Checks that <see cref="OcspStapleVerifier.VerifyForSchannelRevocationCheck" /> takes no answer
/// signed by an Ed25519 delegated responder as verified, good or revoked, as CryptoAPI reports
/// such an answer's status unknown, while <see cref="OcspStapleVerifier.Verify" /> accepts it as
/// OpenSSL does; an ECDSA P-521 responder's answer still passes both (STD-252, ADR-1534).
/// </summary>
[TestClass]
public sealed class OcspEd25519ResponderTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(OcspStapleStatus.Good)]
    [DataRow(OcspStapleStatus.Revoked)]
    public void VerifyForSchannelRevocationCheck_Ed25519ResponderAnswer_IsNotVerified(OcspStapleStatus certStatus)
    {
        using OcspTestPki pki = new();
        byte[] privateKey = RandomNumberGenerator.GetBytes(Cryptography.Ed25519.PrivateKeySize);
        byte[] rawPublicKey = new byte[Cryptography.Ed25519.PublicKeySize];
        Cryptography.Ed25519.ComputePublicKey(privateKey, rawPublicKey);
        using X509Certificate2 responder = IssueResponder(pki, new PublicKey(new Oid(TlsSignatureScheme.Ed25519Oid), null, new AsnEncodedData(rawPublicKey)));
        byte[] response = (pki.Response(Now) with
        {
            CertStatus = certStatus,
            Signer = (OcspResponseBuilder.AlgorithmIdentifier(TlsSignatureScheme.Ed25519Oid, null), data => SignEd25519(privateKey, data)),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();
        Diagnostics.Arrange("answer", certStatus);

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus openSsl = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("Schannel status", OcspStapleStatus.SignatureInvalid, schannel);
        Diagnostics.Assert("--cert-status status", certStatus, openSsl);
        Assert.AreEqual(OcspStapleStatus.SignatureInvalid, schannel);
        Assert.AreEqual(certStatus, openSsl);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_P521ResponderAnswer_IsGood()
    {
        using OcspTestPki pki = new();
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP521);
        using X509Certificate2 responder = IssueResponder(pki, new X509CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256).PublicKey);
        byte[] response = (pki.Response(Now) with
        {
            Signer = OcspResponseBuilder.EcdsaSigner(key),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();
        Diagnostics.Arrange("responder key", "ECDSA P-521");

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus openSsl = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("Schannel status", OcspStapleStatus.Good, schannel);
        Diagnostics.Assert("--cert-status status", OcspStapleStatus.Good, openSsl);
        Assert.AreEqual(OcspStapleStatus.Good, schannel);
        Assert.AreEqual(OcspStapleStatus.Good, openSsl);
    }

    private static byte[] SignEd25519(byte[] privateKey, byte[] data)
    {
        byte[] signature = new byte[Cryptography.Ed25519.SignatureSize];
        Cryptography.Ed25519.Sign(privateKey, data, signature);
        return signature;
    }

    /// <summary>A delegated responder for OCSP signing over <paramref name="publicKey" />, signed by the test CA, with <c>id-pkix-ocsp-nocheck</c> as in the finding.</summary>
    private static X509Certificate2 IssueResponder(OcspTestPki pki, PublicKey publicKey)
    {
        X509CertificateRequest request = new(new X500DistinguishedName("CN=Test Delegated OCSP Responder"), publicKey, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        request.CertificateExtensions.Add(new X509Extension("1.3.6.1.5.5.7.48.1.5", [0x05, 0x00], false));
        return request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), Now.AddDays(-1), Now.AddDays(1), [0x7b]);
    }
}

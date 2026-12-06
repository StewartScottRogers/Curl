using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Testing;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// Checks that <see cref="OcspStapleVerifier.VerifyForSchannelRevocationCheck" /> takes an answer signed
/// with <c>md5WithRSAEncryption</c> as CryptoAPI does, while a wrong MD5 signature is still refused, and
/// <see cref="OcspStapleVerifier.Verify" /> keeps refusing MD5 for <c>--cert-status</c> (STD-309, ADR-1548).
/// </summary>
[TestClass]
public sealed class FitnessStd309Tests
{
    private const string Md5WithRsaOid = "1.2.840.113549.1.1.4";

    private static readonly byte[] AsnNull = [0x05, 0x00];

    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(false, OcspStapleStatus.Good)]
    [DataRow(true, OcspStapleStatus.SignatureInvalid)]
    public void VerifyForSchannelRevocationCheck_Md5WithRsaAnswer_IsTakenOnlyWhenItsSignatureVerifies(bool corruptSignature, OcspStapleStatus expectedSchannel)
    {
        using OcspTestPki pki = new();
        using RSA rsa = RSA.Create(2048);
        using X509Certificate2 responder = RsaResponder(pki, rsa);
        byte[] response = (pki.Response(Now) with
        {
            Signer = (OcspResponseBuilder.AlgorithmIdentifier(Md5WithRsaOid, AsnNull),
                data => rsa.SignData(data, HashAlgorithmName.MD5, RSASignaturePadding.Pkcs1)),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
            CorruptSignature = corruptSignature,
        }).Build();
        Diagnostics.Arrange("MD5 signature corrupted", corruptSignature);

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("Schannel status", expectedSchannel, schannel);
        Diagnostics.Assert("--cert-status status", OcspStapleStatus.SignatureInvalid, certStatus);
        Assert.AreEqual(expectedSchannel, schannel);
        Assert.AreEqual(OcspStapleStatus.SignatureInvalid, certStatus);
    }

    private static X509Certificate2 RsaResponder(OcspTestPki pki, RSA rsa)
    {
        X509CertificateRequest request = new(new X500DistinguishedName("CN=RSA OCSP Responder"), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        return request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), Now.AddDays(-1), Now.AddDays(1), [0x7a]);
    }
}

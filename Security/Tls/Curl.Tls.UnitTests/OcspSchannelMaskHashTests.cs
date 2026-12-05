using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Testing;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// Checks that <see cref="OcspStapleVerifier.VerifyForSchannelRevocationCheck" /> takes no
/// RSASSA-PSS-signed answer whose MGF1 hash differs from its signature hash as verified, as
/// CryptoAPI reports such an answer's status unknown, while <see cref="OcspStapleVerifier.Verify" />
/// accepts it as OpenSSL does (STD-244, ADR-1501).
/// </summary>
[TestClass]
public sealed class OcspSchannelMaskHashTests
{
    private const string Sha1Oid = "1.3.14.3.2.26";
    private const string Sha384Oid = "2.16.840.1.101.3.4.2.2";
    private const string Sha512Oid = "2.16.840.1.101.3.4.2.3";

    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Sha384Oid, "SHA384", OcspResponseBuilder.Sha256Oid, "SHA256", 48, OcspStapleStatus.SignatureInvalid)]
    [DataRow(OcspResponseBuilder.Sha256Oid, "SHA256", Sha512Oid, "SHA512", 32, OcspStapleStatus.SignatureInvalid)]
    [DataRow(OcspResponseBuilder.Sha256Oid, "SHA256", Sha1Oid, "SHA1", 32, OcspStapleStatus.SignatureInvalid)]
    [DataRow(Sha384Oid, "SHA384", Sha384Oid, "SHA384", 48, OcspStapleStatus.Good)]
    [DataRow(Sha512Oid, "SHA512", Sha512Oid, "SHA512", 64, OcspStapleStatus.Good)]
    public void VerifyForSchannelRevocationCheck_PssAnswer_IsTakenOnlyWhenItsMaskHashIsItsHash(
        string hashOid, string hashName, string maskHashOid, string maskHashName, int saltLength, OcspStapleStatus expected)
    {
        using OcspTestPki pki = new();
        using RSA rsa = RSA.Create(2048);
        using X509Certificate2 responder = RsaResponder(pki, rsa);
        HashAlgorithmName hash = new(hashName);
        HashAlgorithmName maskHash = new(maskHashName);
        byte[] response = (pki.Response(Now) with
        {
            Signer = (OcspResponseBuilder.PssAlgorithmIdentifier(hashOid, maskHashOid, saltLength),
                data => TestRsaPssSignature.Sign(rsa, data, hash, maskHash, saltLength)),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();
        Diagnostics.Arrange("hash, MGF1 hash and salt", $"{hashName}, {maskHashName}, {saltLength}");

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("Schannel status", expected, schannel);
        Diagnostics.Assert("--cert-status status", OcspStapleStatus.Good, certStatus);
        Assert.AreEqual(expected, schannel);
        Assert.AreEqual(OcspStapleStatus.Good, certStatus);
    }

    private static X509Certificate2 RsaResponder(OcspTestPki pki, RSA rsa)
    {
        X509CertificateRequest request = new(new X500DistinguishedName("CN=RSA OCSP Responder"), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        return request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), Now.AddDays(-1), Now.AddDays(1), [0x7a]);
    }
}

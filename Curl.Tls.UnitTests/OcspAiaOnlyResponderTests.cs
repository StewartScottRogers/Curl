using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary>
/// STD-248: a delegated OCSP responder whose only revocation pointer is an AIA
/// <c>id-ad-ocsp</c> location needs a revocation check for Schannel, like one with a CRL
/// distribution point (ADR-1488), unless it carries <c>id-pkix-ocsp-nocheck</c>.
/// </summary>
[TestClass]
public sealed class OcspAiaOnlyResponderTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow(true, false, OcspStapleStatus.ResponderNotAuthorised)]
    [DataRow(true, true, OcspStapleStatus.Good)]
    [DataRow(false, false, OcspStapleStatus.Good)]
    public void VerifyForSchannelRevocationCheck_ResponderWithAiaOcspLocation_NeedsOcspNoCheck(bool aia, bool noCheck, OcspStapleStatus expected)
    {
        using OcspTestPki pki = new();
        using ECDsa responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 responder = IssueResponder(pki, responderKey, aia, noCheck);
        byte[] response = (pki.Response(Now) with
        {
            Signer = OcspResponseBuilder.EcdsaSigner(responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Assert.AreEqual(expected, schannel);
        Assert.AreEqual(OcspStapleStatus.Good, certStatus);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_RevokedFromResponderWithOnlyAiaOcspLocation_IsNotAuthorisedSoItCannotRevoke()
    {
        using OcspTestPki pki = new();
        using ECDsa responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 responder = IssueResponder(pki, responderKey, aia: true, noCheck: false);
        byte[] response = (pki.Response(Now) with
        {
            CertStatus = OcspStapleStatus.Revoked,
            Signer = OcspResponseBuilder.EcdsaSigner(responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;

        Assert.AreEqual(OcspStapleStatus.ResponderNotAuthorised, schannel);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_ResponderWithOnlyCaIssuersAccess_IsStillAccepted()
    {
        using OcspTestPki pki = new();
        using ECDsa responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        X509CertificateRequest request = new("CN=Test OCSP Responder", responderKey, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(null, ["http://127.0.0.1:1/ca.cer"], false));
        using X509Certificate2 responder = request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), DateTimeOffset.UtcNow.AddDays(29), [0x7b]);
        byte[] response = (pki.Response(Now) with
        {
            Signer = OcspResponseBuilder.EcdsaSigner(responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;

        Assert.AreEqual(OcspStapleStatus.Good, schannel);
    }

    [TestMethod]
    public void VerifyForSchannelRevocationCheck_ResponderWithOnlyAFreshestCrl_IsStillAccepted()
    {
        using OcspTestPki pki = new();
        using ECDsa responderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        X509CertificateRequest request = new("CN=Test OCSP Responder", responderKey, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        byte[] distributionPoints = CertificateRevocationListBuilder.BuildCrlDistributionPointExtension(["http://127.0.0.1:1/delta.crl"]).RawData;
        request.CertificateExtensions.Add(new X509Extension("2.5.29.46", distributionPoints, false));
        using X509Certificate2 responder = request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), DateTimeOffset.UtcNow.AddDays(29), [0x7d]);
        byte[] response = (pki.Response(Now) with
        {
            Signer = OcspResponseBuilder.EcdsaSigner(responderKey),
            ResponderName = responder.SubjectName.RawData,
            Certificates = [responder.RawData],
        }).Build();

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;

        Assert.AreEqual(OcspStapleStatus.Good, schannel);
    }

    private static X509Certificate2 IssueResponder(OcspTestPki pki, ECDsa key, bool aia, bool noCheck)
    {
        X509CertificateRequest request = new("CN=Test OCSP Responder", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(OcspTestPki.OcspSigningOid)], false));
        if (aia)
        {
            request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(["http://127.0.0.1:1/ocsp"], null, false));
        }

        if (noCheck)
        {
            request.CertificateExtensions.Add(new X509Extension("1.3.6.1.5.5.7.48.1.5", [0x05, 0x00], false));
        }

        return request.Create(pki.Ca.SubjectName, X509SignatureGenerator.CreateForECDsa(pki.CaKey), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), DateTimeOffset.UtcNow.AddDays(29), [0x7c]);
    }
}

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Tls;

/// <summary><see cref="CertificateIssuance" /> against RFC 5280 section 6.1.3: the names chain and the signature verifies.</summary>
[TestClass]
public sealed class CertificateIssuanceTests
{
    private const string UnknownAlgorithmOid = "1.3.6.1.4.1.99999.1";

    [TestMethod]
    public void IsIssuedBy_TheCaThatSignedIt_IsTrue()
    {
        using OcspTestPki pki = new();

        Assert.IsTrue(CertificateIssuance.IsIssuedBy(pki.Leaf.RawData, pki.Ca.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_ASelfSignedCertificateAndItself_IsTrue()
    {
        using OcspTestPki pki = new();

        Assert.IsTrue(CertificateIssuance.IsIssuedBy(pki.Ca.RawData, pki.Ca.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_AnRsaCa_IsTrue()
    {
        using RSA caKey = RSA.Create(2048);
        using ECDsa leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        X509CertificateRequest caRequest = new("CN=RSA CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using X509Certificate2 ca = caRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        X509CertificateRequest leafRequest = new("CN=localhost", leafKey, HashAlgorithmName.SHA256);
        using X509Certificate2 leaf = leafRequest.Create(
            ca.SubjectName, X509SignatureGenerator.CreateForRSA(caKey, RSASignaturePadding.Pkcs1), ca.NotBefore, ca.NotAfter, [1]);

        Assert.IsTrue(CertificateIssuance.IsIssuedBy(leaf.RawData, ca.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_ACertificateOfAnotherName_IsFalse()
    {
        using OcspTestPki pki = new();

        Assert.IsFalse(CertificateIssuance.IsIssuedBy(pki.Leaf.RawData, pki.Leaf.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_TheRightNameWithAnotherKey_IsFalse()
    {
        using OcspTestPki pki = new();
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 forged = pki.ForgeResponder(key);

        Assert.IsFalse(CertificateIssuance.IsIssuedBy(forged.RawData, pki.Ca.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_AnUnknownSignatureAlgorithm_IsFalse()
    {
        using OcspTestPki pki = new();

        Assert.IsFalse(CertificateIssuance.IsIssuedBy(WithUnknownSignatureAlgorithm(pki.Leaf.RawData), pki.Ca.RawData));
    }

    [TestMethod]
    public void IsIssuedBy_BytesThatAreNoCertificate_IsFalse()
    {
        using OcspTestPki pki = new();

        Assert.IsFalse(CertificateIssuance.IsIssuedBy([1, 2, 3], pki.Ca.RawData));
        Assert.IsFalse(CertificateIssuance.IsIssuedBy(pki.Leaf.RawData, [1, 2, 3]));
    }

    [TestMethod]
    public void IsIssuedBy_NullArguments_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => CertificateIssuance.IsIssuedBy(null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => CertificateIssuance.IsIssuedBy([], null!));
    }

    private static byte[] WithUnknownSignatureAlgorithm(byte[] certificate)
    {
        AsnReader outer = new AsnReader(certificate, AsnEncodingRules.DER).ReadSequence();
        byte[] tbs = outer.ReadEncodedValue().ToArray();
        outer.ReadEncodedValue();
        byte[] signature = outer.ReadEncodedValue().ToArray();
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(tbs);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(UnknownAlgorithmOid);
            }

            writer.WriteEncodedValue(signature);
        }

        return writer.Encode();
    }
}

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>
/// A certificate whose authority key identifier is its own subject key identifier, as sigstore-conformance's
/// <c>intoto-with-custom-trust-root</c> has for its timestamp authority. Windows takes it for self-signed.
/// </summary>
[TestClass]
public sealed class TrustedCertificateAuthorityTests
{
    private const string TimeStamping = "1.3.6.1.5.5.7.3.8";
    private const string CodeSigning = "1.3.6.1.5.5.7.3.3";

    private static readonly DateTimeOffset Start = SigstoreFixture.IssuedAt;

    private readonly ECDsa rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [TestCleanup]
    public void CleanUp() => rootKey.Dispose();

    [TestMethod]
    [DataRow("SHA256")]
    [DataRow("SHA384")]
    [DataRow("SHA512")]
    public void IssuerKeyOf_AListedCertificateThatNamesItselfAsItsIssuersKey_IsTheListedIssuers_Rfc5280Section6_1_3(string hash)
    {
        using var root = Root(rootKey);
        using var certificate = Issue(root, X509SignatureGenerator.CreateForECDsa(rootKey), new HashAlgorithmName(hash));

        CollectionAssert.AreEqual(rootKey.ExportSubjectPublicKeyInfo(), IssuerKeyOf(certificate, [certificate, root]));
    }

    [TestMethod]
    public void IssuerKeyOf_AListedCertificateByAnRsaIssuer_IsTheListedIssuers()
    {
        using var rsa = RSA.Create(2048);
        using var root = Root(rsa);
        using var certificate = Issue(root, X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256);

        CollectionAssert.AreEqual(rsa.ExportSubjectPublicKeyInfo(), IssuerKeyOf(certificate, [certificate, root]));
    }

    [TestMethod]
    public void IssuerKeyOf_AListedCertificate_OnlyInItsLifetimeAndForItsUsage()
    {
        using var root = Root(rootKey);
        using var certificate = Issue(root, X509SignatureGenerator.CreateForECDsa(rootKey), HashAlgorithmName.SHA256);
        X509Certificate2Collection listed = [certificate, root];

        Assert.IsNotNull(IssuerKeyOf(certificate, listed, Start));
        Assert.IsNotNull(IssuerKeyOf(certificate, listed, Start.AddDays(1)));
        Assert.IsNull(IssuerKeyOf(certificate, listed, Start.AddSeconds(-1)));
        Assert.IsNull(IssuerKeyOf(certificate, listed, Start.AddDays(1).AddSeconds(1)));
        Assert.IsNull(IssuerKeyOf(certificate, listed, usage: CodeSigning));
    }

    [TestMethod]
    public void IssuerKeyOf_AListedCertificateItsListedIssuerDidNotSign_IsNone()
    {
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(rootKey);
        using var otherName = Root(rootKey, name: "CN=other");
        using var forged = Issue(root, X509SignatureGenerator.CreateForECDsa(otherKey), HashAlgorithmName.SHA256);
        using var sha1 = Issue(root, new Sha1Generator(rootKey), HashAlgorithmName.SHA256);
        using var genuine = Issue(root, X509SignatureGenerator.CreateForECDsa(rootKey), HashAlgorithmName.SHA256);

        Assert.IsNull(IssuerKeyOf(forged, [forged, root]));
        Assert.IsFalse(CertificateKeySignature.VerifiesOn(sha1, root), "a hash that is not SHA-2");
        Assert.IsNull(IssuerKeyOf(genuine, [genuine, otherName]), "an issuer of another name");
        Assert.IsNull(IssuerKeyOf(genuine, [genuine]), "no issuer listed");
    }

    [TestMethod]
    public void IssuerKeyOf_AnIssuerThatMayNotIssueOrIsExpired_IsNone_Rfc5280Section6_1_4()
    {
        using var noAuthority = Root(rootKey, authority: false);
        using var noCertificateSigning = Root(rootKey, usage: X509KeyUsageFlags.DigitalSignature);
        using var expired = Root(rootKey, end: Start.AddHours(1));
        using var withoutUsage = Root(rootKey, usage: null);

        foreach (var root in new[] { noAuthority, noCertificateSigning, expired, withoutUsage })
        {
            using var certificate = Issue(root, X509SignatureGenerator.CreateForECDsa(rootKey), HashAlgorithmName.SHA256);
            var key = IssuerKeyOf(certificate, [certificate, root], Start.AddHours(2));

            Assert.AreEqual(root == withoutUsage, key is not null);
        }
    }

    private static byte[]? IssuerKeyOf(X509Certificate2 certificate, X509Certificate2Collection listed, DateTimeOffset? time = null, string usage = TimeStamping) =>
        new TrustedCertificateAuthority(listed, ValidityPeriod.Always).IssuerKeyOf(certificate, time ?? Start.AddMinutes(1), usage);

    private static X509Certificate2 Root(AsymmetricAlgorithm key, string name = "CN=authority", bool authority = true, X509KeyUsageFlags? usage = X509KeyUsageFlags.KeyCertSign, DateTimeOffset? end = null)
    {
        var request = key is ECDsa ecdsa
            ? new CertificateRequest(name, ecdsa, HashAlgorithmName.SHA256)
            : new CertificateRequest(name, (RSA)key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(authority, false, 0, true));
        if (usage is { } flags)
        {
            request.CertificateExtensions.Add(new X509KeyUsageExtension(flags, true));
        }

        return request.CreateSelfSigned(Start.AddYears(-1), end ?? Start.AddYears(1));
    }

    private static X509Certificate2 Issue(X509Certificate2 root, X509SignatureGenerator generator, HashAlgorithmName hash)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new("CN=signer", key, hash);
        X509SubjectKeyIdentifierExtension ownKey = new(request.PublicKey, false);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(TimeStamping)], true));
        request.CertificateExtensions.Add(ownKey);
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(ownKey));
        return request.Create(root.SubjectName, generator, Start, Start.AddDays(1), [1, 2, 3]);
    }

    /// <summary>Signs as <c>ecdsa-with-SHA1</c>, which .NET has no generator for.</summary>
    private sealed class Sha1Generator(ECDsa key) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm) => [0x30, 0x09, 0x06, 0x07, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x01];

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) => key.SignHash(SHA1.HashData(data), DSASignatureFormat.Rfc3279DerSequence);

        protected override PublicKey BuildPublicKey() => new(key);
    }
}

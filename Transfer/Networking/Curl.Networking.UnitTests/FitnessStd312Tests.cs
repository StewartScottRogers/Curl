using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-312: with <c>--crlfile</c> the OpenSSL build never picks a delta list or a
/// list whose authority key identifier names another key than the issuer's as the list for a
/// certificate, so each is "no list found" (<c>unable to get certificate CRL (3)</c>), not
/// <c>different CRL scope (44)</c> or <c>CRL signature failure (8)</c>. The finding quotes curl
/// 8.23.0 with OpenSSL.
/// </summary>
[TestClass]
public sealed class FitnessStd312Tests
{
    private const string AuthorityKeyIdentifier = "2.5.29.35";
    private const string DeltaCrlIndicator = "2.5.29.27";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static X509Certificate2 s_root = null!;

    private static X509Certificate2 s_leaf = null!;

    private string _directory = null!;

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        s_root = CertificateRevocationListTests.CreateAuthority("CN=STD312 Root", RSA.Create(2048));
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=leaf.example", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        s_leaf = request.Create(s_root, Now.AddDays(-1), Now.AddDays(1), [7]);
    }

    [ClassCleanup]
    public static void DisposeCertificates()
    {
        s_root.Dispose();
        s_leaf.Dispose();
    }

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "Curl.Networking.UnitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public void Refusal_OnlyADeltaList_IsUnableToGetTheList()
    {
        var delta = TestRevocationList.Extension(DeltaCrlIndicator, true, [0x02, 0x01, 0x01]);

        var refusal = Load(List(delta)).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.UnableToGetCertificateRevocationList, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAListWithAnotherKeysIdentifierSignedByThatKey_IsUnableToGetTheList()
    {
        using var other = CertificateRevocationListTests.CreateAuthority("CN=STD312 Other", RSA.Create(2048));
        var identifier = Authority(keyIdentifier: SubjectKeyIdentifier(other));
        var list = TestRevocationList.Write(other, issuerName: s_root.SubjectName, thisUpdate: Now.AddMinutes(-8), nextUpdate: Now.AddDays(1), extensions: [identifier]);

        var refusal = Load(list).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.UnableToGetCertificateRevocationList, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAListWithAnotherCertificatesSerialNumber_IsUnableToGetTheList()
    {
        var refusal = Load(List(Authority(serialNumber: [0x7F]))).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.UnableToGetCertificateRevocationList, refusal);
    }

    [TestMethod]
    public void Refusal_ListNamingTheIssuersKeyAndSerialNumber_IsAccepted()
    {
        var identifier = Authority(keyIdentifier: SubjectKeyIdentifier(s_root), serialNumber: s_root.SerialNumberBytes.ToArray());

        var refusal = Load(List(identifier)).Refusal(s_leaf, s_root, Now);

        Assert.IsNull(refusal);
    }

    [TestMethod]
    public void Refusal_ListWhoseIdentifierNamesAnIssuerNameToo_IsAccepted()
    {
        var identifier = Authority(keyIdentifier: SubjectKeyIdentifier(s_root), issuerNames: true);

        var refusal = Load(List(identifier)).Refusal(s_leaf, s_root, Now);

        Assert.IsNull(refusal);
    }

    [TestMethod]
    public void Refusal_ListWithAnIssuerAlternativeNameExtension_IsAccepted()
    {
        var alternativeName = TestRevocationList.Extension("2.5.29.18", false, [0x30, 0x00]);

        var refusal = Load(List(alternativeName)).Refusal(s_leaf, s_root, Now);

        Assert.IsNull(refusal);
    }

    [TestMethod]
    public void AuthorityKeyFits_IssuerWithoutSubjectKeyIdentifier_IgnoresTheKeyIdentifier()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=STD312 Bare", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var bare = request.CreateSelfSigned(Now.AddDays(-1), Now.AddDays(1));
        var list = CertificateRevocationList.Decode(List(Authority(keyIdentifier: [1, 2, 3])));

        Assert.IsTrue(list.AuthorityKeyFits(bare));
    }

    private static byte[] SubjectKeyIdentifier(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509SubjectKeyIdentifierExtension>().Single().SubjectKeyIdentifierBytes.ToArray();

    private static byte[] Authority(byte[]? keyIdentifier = null, byte[]? serialNumber = null, bool issuerNames = false)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            if (keyIdentifier is not null)
            {
                writer.WriteOctetString(keyIdentifier, new Asn1Tag(TagClass.ContextSpecific, 0));
            }

            if (issuerNames)
            {
                using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
                {
                }
            }

            if (serialNumber is not null)
            {
                writer.WriteInteger(new System.Numerics.BigInteger(serialNumber, isUnsigned: false, isBigEndian: true), new Asn1Tag(TagClass.ContextSpecific, 2));
            }
        }

        return TestRevocationList.Extension(AuthorityKeyIdentifier, false, writer.Encode());
    }

    private static byte[] List(byte[] extension) =>
        TestRevocationList.Write(
            s_root,
            thisUpdate: Now.AddMinutes(-8),
            nextUpdate: Now.AddDays(1),
            extensions: [extension]);

    private CertificateRevocationListFile Load(params byte[][] lists)
    {
        var path = Path.Combine(_directory, "lists.pem");
        File.WriteAllText(path, string.Concat(lists.Select(TestRevocationList.Pem)));
        return CertificateRevocationListFile.Load(path);
    }
}

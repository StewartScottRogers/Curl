using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// <see cref="CertificateRevocationListFile.Refusal" /> picks a list as OpenSSL's <c>get_crl_sk</c> does (STD-245):
/// a list without an unhandled critical extension, then one in scope, then one valid now, then the newest
/// <c>thisUpdate</c>; an indirect list is never taken; a list chosen out of scope is <c>different CRL scope (44)</c>
/// and one with an unknown critical extension <c>unhandled critical CRL extension (36)</c>.
/// </summary>
[TestClass]
public sealed class CertificateRevocationListFileScopeTests
{
    private const string IssuingDistributionPoint = "2.5.29.28";
    private const string UnknownCriticalOid = "1.2.3.4.5";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static X509Certificate2 s_root = null!;

    private static X509Certificate2 s_leaf = null!;

    private string _directory = null!;

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        s_root = CertificateRevocationListTests.CreateAuthority("CN=STD245 Root", RSA.Create(2048));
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
    public void Refusal_NewerListOnlyForCaCertsBesideAnOlderOneRevokingTheLeaf_IsCertificateRevoked()
    {
        var revoking = List(Now.AddMinutes(-10), revoked: true);
        var onlyCa = List(Now.AddMinutes(-8), Idp([0x82, 0x01, 0xFF]));

        var refusal = Load(revoking, onlyCa).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.CertificateRevoked, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAListForCaCerts_IsDifferentCrlScope()
    {
        var refusal = Load(List(Now.AddMinutes(-8), Idp([0x82, 0x01, 0xFF]))).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.DifferentCrlScope, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAListNamingADistributionPointTheLeafLacks_IsDifferentCrlScope()
    {
        var address = "http://crl.test/int1.crl"u8.ToArray();
        byte[] name = [0xA0, (byte)(address.Length + 4), 0xA0, (byte)(address.Length + 2), 0x86, (byte)address.Length, .. address];

        var refusal = Load(List(Now.AddMinutes(-8), Idp(name))).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.DifferentCrlScope, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAnIndirectList_IsUnableToGetTheList()
    {
        var refusal = Load(List(Now.AddMinutes(-8), Idp([0x84, 0x01, 0xFF]))).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.UnableToGetCertificateRevocationList, refusal);
    }

    [TestMethod]
    public void Refusal_OnlyAListWithAnUnknownCriticalExtension_IsUnhandledCriticalCrlExtension()
    {
        var unknown = TestRevocationList.Extension(UnknownCriticalOid, true, [0x05, 0x00]);

        var refusal = Load(List(Now.AddMinutes(-8), unknown)).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.UnhandledCriticalCrlExtension, refusal);
    }

    [TestMethod]
    public void Refusal_NewerListWithAnUnknownCriticalExtensionBesideAnOlderOneRevokingTheLeaf_IsCertificateRevoked()
    {
        var unknown = TestRevocationList.Extension(UnknownCriticalOid, true, [0x05, 0x00]);

        var refusal = Load(List(Now.AddMinutes(-10), revoked: true), List(Now.AddMinutes(-8), unknown)).Refusal(s_leaf, s_root, Now);

        Assert.AreEqual(OpenSslVerifyResult.CertificateRevoked, refusal);
    }

    private static byte[] Idp(byte[] fields) =>
        TestRevocationList.Extension(IssuingDistributionPoint, true, [0x30, (byte)fields.Length, .. fields]);

    private static byte[] List(DateTimeOffset thisUpdate, byte[]? extension = null, bool revoked = false) =>
        TestRevocationList.Write(
            s_root,
            thisUpdate: thisUpdate,
            nextUpdate: Now.AddDays(1),
            revokedSerialNumbers: revoked ? [[7]] : null,
            extensions: extension is null ? null : [extension]);

    private CertificateRevocationListFile Load(params byte[][] lists)
    {
        var path = Path.Combine(_directory, "lists.pem");
        File.WriteAllText(path, string.Concat(lists.Select(TestRevocationList.Pem)));
        return CertificateRevocationListFile.Load(path);
    }
}

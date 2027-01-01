using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7378, measured with curl 8.24.0 on Linux: a PKCS#12 key of another certificate is exit 58 even when both carry the same
/// <c>localKeyID</c>, and an RSA key with a wrong part that the others give is used (exit 0). A key whose private exponent and CRT
/// parts are all wrong is loaded and signs what the server refuses, so the handshake fails as curl's does (exit 56 under TLS
/// 1.3, 35 under TLS 1.2).
/// </summary>
[TestClass]
public sealed class Pkcs12MismatchedRsaKeyTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Passphrase = "secret";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-mismatched-key-" + Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public void DeleteFiles()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("d")]
    [DataRow("p")]
    [DataRow("q")]
    [DataRow("dP")]
    [DataRow("dQ")]
    [DataRow("qInv")]
    [DataRow("dP dQ qInv")]
    [DataRow("")]
    public void AWrongPartThatTheOthersGive_IsUsed(string wrong)
    {
        using var key = RSA.Create(2048);

        var (loaded, failure) = Load(key, PrivateKeyInfoWithWrong(key, wrong), wrong);

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        using (var loadedKey = loaded!.GetRSAPrivateKey())
        {
            byte[] signed = [1, 2, 3];
            Assert.IsTrue(key.VerifyData(signed, loadedKey!.SignData(signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        }
    }

    // The parts themselves, because a platform's loader may recompute them and then hides a wrong repair.
    [TestMethod]
    [DataRow("d")]
    [DataRow("p")]
    [DataRow("q")]
    [DataRow("dP dQ qInv")]
    [DataRow("d dP dQ qInv")]
    public void MadeConsistent_GivesThePartsOfTheRightKey(string wrong)
    {
        using var key = RSA.Create(2048);
        var right = key.ExportParameters(includePrivateParameters: true);

        var repaired = RsaPartsOf(Pkcs12RsaKeyParts.MadeConsistent(PrivateKeyInfoWithWrong(key, wrong)).PrivateKeyInfo);

        CollectionAssert.AreEqual(
            new[] { right.Modulus, right.Exponent, right.P, right.Q, right.DP, right.DQ, right.InverseQ }.Select(part => Unsigned(part!)).ToArray(),
            new[] { repaired.N, repaired.E, repaired.P, repaired.Q, repaired.Dp, repaired.Dq, repaired.QInv });
        Assert.AreEqual(BigInteger.One, repaired.E * repaired.D % (repaired.P - 1));
        Assert.AreEqual(BigInteger.One, repaired.E * repaired.D % (repaired.Q - 1));
    }

    [TestMethod]
    [DataRow("d dP dQ qInv")]
    [DataRow("d dP")]
    public void APrivateExponentAndCrtPartsAllWrong_IsLoadedAndSignsWhatTheServerRefuses(string wrong)
    {
        using var key = RSA.Create(2048);

        var (loaded, failure) = Load(key, PrivateKeyInfoWithWrong(key, wrong), wrong);

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            var presented = HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!;
            const ushort rsaPssRsaeSha256 = 0x0804;
            byte[] content = [1, 2, 3];
            var signature = presented.SigningKey.Sign(rsaPssRsaeSha256, content);
            Assert.IsTrue(presented.SigningKey.CanSign(rsaPssRsaeSha256));
            Assert.IsFalse(key.VerifyData(content, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
            signature[^1] ^= 1;
            Assert.IsTrue(key.VerifyData(content, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        }
    }

    [TestMethod]
    public void APrivateExponentAndCrtPartsAllWrong_KeepsTheFurtherCertificates()
    {
        using var key = RSA.Create(2048);
        using var other = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        using var further = CertificateFor(Rsa, other.ExportRSAPublicKey());

        var (loaded, failure) = LoadFile(
            CertificateBag(certificate),
            CertificateBag(further),
            KeyBag(PrivateKeyInfoWithWrong(key, "d dP dQ qInv")));

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.AreEqual(2, HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!.CertificateChain.Count);
        }
    }

    // LibreSSL's build keeps such a key as the file holds it, for the loader to refuse.
    [TestMethod]
    public void APrivateExponentAndCrtPartsAllWrong_UnderLegacySchemes_IsNotMarkedAsSigningWrongly()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        var file = WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(KeyBag(PrivateKeyInfoWithWrong(key, "d dP dQ qInv"))));

        Pkcs12Decryption.WithFirstKeyAlone(file, Passphrase, withLegacySchemes: true, out var signsWrongly);

        Assert.IsFalse(signsWrongly);
    }

    [TestMethod]
    [DataRow("p q")]
    public void TooManyWrongParts_AreExit58(string wrong)
    {
        using var key = RSA.Create(2048);

        var (loaded, failure) = Load(key, PrivateKeyInfoWithWrong(key, wrong), wrong);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AKeyOfAnotherCertificateWithItsLocalKeyId_IsExit58(bool isEllipticCurve)
    {
        using var rsa = RSA.Create(2048);
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var otherRsa = RSA.Create(2048);
        using var otherEcdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = isEllipticCurve
            ? new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=client", ecdsa, HashAlgorithmName.SHA256)
            : new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=client", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var privateKeyInfo = isEllipticCurve ? otherEcdsa.ExportPkcs8PrivateKey() : otherRsa.ExportPkcs8PrivateKey();

        var (loaded, failure) = LoadFile(WithLocalKeyId(CertificateBag(certificate)), WithLocalKeyId(KeyBag(privateKeyInfo)));

        Report("key of another certificate", failure);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
    }

    [TestMethod]
    public void MadeConsistent_AKeyWithNoPrime_AndBytesThatAreNoKey_AreLeftAsTheyAre()
    {
        byte[] noPrime = Sequence(
            Integer([0]),
            Sequence(ObjectIdentifier(Rsa), Encode(writer => writer.WriteNull())),
            OctetString(Sequence([.. Enumerable.Range(0, 9).Select(_ => Integer([0]))])));
        byte[] noKey = [1, 2, 3];

        CollectionAssert.AreEqual(noPrime, Pkcs12RsaKeyParts.MadeConsistent(noPrime).PrivateKeyInfo);
        CollectionAssert.AreEqual(noKey, Pkcs12RsaKeyParts.MadeConsistent(noKey).PrivateKeyInfo);
    }

    // Only an RSA or EC key is made to sign for its certificate.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // macOS makes no 2048-bit DSA key for the test to load.
    public void ADsaKey_IsLoadedWithItsCertificate()
    {
        using var key = DSA.Create(2048);
        using var issuer = RSA.Create(2048);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest(
            new X500DistinguishedName("CN=client"), PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _), HashAlgorithmName.SHA256);
        using var certificate = request.Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuer, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1]);

        // Windows pairs a DSA key with its certificate by their localKeyID.
        var (loaded, failure) = LoadFile(WithLocalKeyId(CertificateBag(certificate)), WithLocalKeyId(KeyBag(key.ExportPkcs8PrivateKey())));

        Report("DSA key", failure);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    private (X509Certificate2? Certificate, ConnectResult? Failure) Load(RSA key, byte[] privateKeyInfo, string wrong)
    {
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        var result = LoadFile(CertificateBag(certificate), KeyBag(privateKeyInfo));
        Report("wrong " + wrong, result.Failure);
        return result;
    }

    private (X509Certificate2? Certificate, ConnectResult? Failure) LoadFile(byte[] certificateBag, byte[] keyBag) =>
        LoadSafes(Safe(certificateBag), Safe(keyBag));

    private (X509Certificate2? Certificate, ConnectResult? Failure) LoadFile(byte[] certificateBag, byte[] furtherBag, byte[] keyBag) =>
        LoadSafes(Safe(certificateBag, furtherBag), Safe(keyBag));

    private (X509Certificate2? Certificate, ConnectResult? Failure) LoadSafes(params byte[][] safes)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, WithMac(Passphrase, safes));
        return ClientCertificateLoader.LoadAsOpenSslBuild(path, Passphrase, null, "P12", null);
    }

    private void Report(string content, ConnectResult? failure)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("content", content);
        diagnostics.Act("failure", failure?.ErrorMessage);
        diagnostics.Assert("exit code", "as curl 8.24.0", failure?.ExitCode);
    }

    private static byte[] PrivateKeyInfoWithWrong(RSA key, string wrong)
    {
        var parts = key.ExportParameters(includePrivateParameters: true);
        byte[] Part(string name, byte[] right)
        {
            var part = (byte[])right.Clone();
            part[^1] ^= (byte)(wrong.Split(' ').Contains(name) ? 2 : 0);
            return part;
        }

        var rsaKey = Sequence(
            Integer([0]),
            Integer(parts.Modulus!),
            Integer(parts.Exponent!),
            Integer(Part("d", parts.D!)),
            Integer(Part("p", parts.P!)),
            Integer(Part("q", parts.Q!)),
            Integer(Part("dP", parts.DP!)),
            Integer(Part("dQ", parts.DQ!)),
            Integer(Part("qInv", parts.InverseQ!)));
        return Sequence(Integer([0]), Sequence(ObjectIdentifier(Rsa), Encode(writer => writer.WriteNull())), OctetString(rsaKey));
    }

    private static byte[] Integer(byte[] unsigned) => Encode(writer => writer.WriteInteger(Unsigned(unsigned)));

    private static BigInteger Unsigned(byte[] bigEndian) => new(bigEndian, isUnsigned: true, isBigEndian: true);

    // The integers of the RSAPrivateKey after its version, in the order of RFC 8017 appendix A.1.2.
    private static (BigInteger N, BigInteger E, BigInteger D, BigInteger P, BigInteger Q, BigInteger Dp, BigInteger Dq, BigInteger QInv) RsaPartsOf(byte[] privateKeyInfo)
    {
        var info = new AsnReader(privateKeyInfo, AsnEncodingRules.DER).ReadSequence();
        info.ReadInteger();
        info.ReadSequence();
        var key = new AsnReader(info.ReadOctetString(), AsnEncodingRules.DER).ReadSequence();
        key.ReadInteger();
        return (key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger());
    }
}

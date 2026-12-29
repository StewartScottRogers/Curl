using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;
using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// Windows' PKCS#12 import reads a DSA private value shorter than q from the wrong end, so a key with a leading zero byte was
/// refused, or loaded as another key (BL-7573).
/// </summary>
[TestClass]
public sealed class Pkcs12DsaPrivateValueTests
{
    private const string DsaOid = "1.2.840.10040.4.1";

    private static readonly byte[] Q = [0x80, 0x00, 0x00, 0x01];

    [TestMethod]
    [DataRow("020101", "02050000000001")]
    [DataRow("02020102", "02050000000102")]
    [DataRow("0205007FFFFFFF", "0205007FFFFFFF")]
    public void Widened_ADsaKey_HasASignByteAndAsManyOctetsAsQ(string integer, string expected)
    {
        var widened = Pkcs12DsaPrivateValue.Widened(PrivateKeyInfo(DsaOid, Convert.FromHexString(integer)), isReadByWindows: true);

        CollectionAssert.AreEqual(PrivateKeyInfo(DsaOid, Convert.FromHexString(expected)), widened);
    }

    [TestMethod]
    [DataRow(DsaOid, "020100", DisplayName = "a value of zero")]
    [DataRow(DsaOid, "02050100000000", DisplayName = "a value longer than q")]
    [DataRow(DsaOid, "0500", DisplayName = "no INTEGER")]
    [DataRow("1.2.840.113549.1.1.1", "020101", DisplayName = "not DSA")]
    public void Widened_AnythingElse_IsUnchanged(string algorithm, string integer)
    {
        var privateKeyInfo = PrivateKeyInfo(algorithm, Convert.FromHexString(integer));

        Assert.AreSame(privateKeyInfo, Pkcs12DsaPrivateValue.Widened(privateKeyInfo, isReadByWindows: true));
    }

    [TestMethod]
    public void Widened_NotReadByWindows_IsUnchanged()
    {
        var privateKeyInfo = PrivateKeyInfo(DsaOid, [0x02, 0x01, 0x01]);

        Assert.AreSame(privateKeyInfo, Pkcs12DsaPrivateValue.Widened(privateKeyInfo, isReadByWindows: false));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow(32, DisplayName = "as long as q")]
    [DataRow(31, DisplayName = "a leading zero byte")]
    [DataRow(2, DisplayName = "thirty leading zero bytes")]
    public void Load_ADsaKeyByItsPrivateValuesLength_SignsForItsCertificate(int length)
    {
        using var key = KeyWithPrivateValueOfLength(length);
        using var certificate = CertificateOf(key);

        var (loaded, failure) = Load(certificate, key.ExportPkcs8PrivateKey());

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        using (var privateKey = loaded!.GetDSAPrivateKey()!)
        {
            byte[] signed = [1];
            Assert.IsTrue(key.VerifyData(signed, privateKey.SignData(signed, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256));
        }
    }

    // A stand-in for the system's import: a real refused import leaves a key container behind on Windows.
    [TestMethod]
    public void ImportedPkcs12Key_RefusedByTheSystem_IsNotCalledAWrongPassphrase()
    {
        var (certificate, failure) = ClientCertificateLoader.ImportedPkcs12Key(() => throw new CryptographicException(unchecked((int)0x80090027)));

        Assert.IsNull(certificate);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual("could not load PKCS12 client certificate, system error 0x80090027 importing the private key", failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(X509Certificate2 certificate, byte[] privateKeyInfo)
    {
        var directory = Directory.CreateTempSubdirectory("curl-dsa-");
        try
        {
            var path = Path.Combine(directory.FullName, "client.p12");
            File.WriteAllBytes(path, WithMac("secret", Safe(WithLocalKeyId(CertificateBag(certificate))), Safe(WithLocalKeyId(KeyBag(privateKeyInfo)))));
            return ClientCertificateLoader.LoadAsOpenSslBuild(path, "secret", null, "P12", null);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static DSA KeyWithPrivateValueOfLength(int length)
    {
        var key = DSA.Create(2048);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var x = new byte[parameters.Q!.Length];
        x.AsSpan(x.Length - length).Fill(0x5A);
        parameters.X = x;
        var y = BigInteger.ModPow(new(parameters.G!, true, true), new(x, true, true), new(parameters.P!, true, true)).ToByteArray(true, true);
        parameters.Y = new byte[parameters.P!.Length];
        y.CopyTo(parameters.Y, parameters.Y.Length - y.Length);
        key.ImportParameters(parameters);
        return key;
    }

    private static X509Certificate2 CertificateOf(DSA key)
    {
        using var issuer = RSA.Create(2048);
        var publicKey = PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest(new X500DistinguishedName("CN=client"), publicKey, HashAlgorithmName.SHA256);
        return request.Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuer, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1]);
    }

    private static byte[] PrivateKeyInfo(string algorithm, byte[] integer)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(algorithm);
                using (writer.PushSequence())
                {
                    writer.WriteInteger(23);
                    writer.WriteIntegerUnsigned(Q);
                    writer.WriteInteger(4);
                }
            }

            writer.WriteOctetString(integer);
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
            {
            }
        }

        return writer.Encode();
    }
}

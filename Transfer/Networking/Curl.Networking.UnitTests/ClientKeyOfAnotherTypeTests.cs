using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// BL-7259, measured with curl 8.24.0: on OpenSSL 3.5.10 with TLS 1.2 and 1.3, and for LibreSSL with the Windows build over HTTP/3. A
/// <c>--key</c> of another type than the <c>--cert</c> certificate's key is exit 58; another key of the same type, or one of a type the
/// library does not sign with, is exit 43. The keys here have no real contents: their type is read first.
/// </summary>
[TestClass]
public sealed class ClientKeyOfAnotherTypeTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string RsaPss = "1.2.840.113549.1.1.10";

    private const string Ec = "1.2.840.10045.2.1";

    private const string Dsa = "1.2.840.10040.4.1";

    private const string Ed25519 = "1.3.101.112";

    private const string Ed448 = "1.3.101.113";

    private const string MlDsa44 = "2.16.840.1.101.3.4.3.17";

    private const string MlDsa65 = "2.16.840.1.101.3.4.3.18";

    private const string X25519 = "1.3.101.110";

    private const string Passphrase = "secret";

    // OpenSSL's traditional form of an EC key under the pass phrase "secret", made for TraditionalPemKeyDecryptorTests.
    private const string TraditionalEncryptedEcKey =
        "-----BEGIN EC PRIVATE KEY-----\n" +
        "Proc-Type: 4,ENCRYPTED\n" +
        "DEK-Info: AES-128-CBC,187A1E3F0826348FA03230331B10EE09\n" +
        "\n" +
        "NSamY//0tnehu4W7HiXis2rRU00xsDVDl3bcnxXxAazgFYpf5ySLOBZRVH8iTevd\n" +
        "6WIU8GPlw9j4OZrKzd9AXhaDzYUQbRMyZdn+jQzl/wVKVKoh4DESnR0eWO4JRQhV\n" +
        "a+yPgkn0ld3eFoQyNq2PvETe22fKa9bm+ner9VqRZoE=\n" +
        "-----END EC PRIVATE KEY-----\n";

    private static readonly string[] OpenSslTypes = [Rsa, RsaPss, Ec, Dsa, Ed25519, Ed448, MlDsa44, MlDsa65];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Rsa, DisplayName = "an RSA certificate")]
    [DataRow(RsaPss, DisplayName = "an RSASSA-PSS certificate")]
    [DataRow(Ec, DisplayName = "an EC certificate")]
    [DataRow(Dsa, DisplayName = "a DSA certificate")]
    [DataRow(Ed25519, DisplayName = "an Ed25519 certificate")]
    [DataRow(Ed448, DisplayName = "an Ed448 certificate")]
    [DataRow(MlDsa44, DisplayName = "an ML-DSA-44 certificate")]
    [DataRow(MlDsa65, DisplayName = "an ML-DSA-65 certificate")]
    public void OnOpenSsl_AKeyOfEveryOtherType_IsExit58AndOneOfTheSameTypeExit43(string certificateType)
    {
        foreach (var keyType in OpenSslTypes)
        {
            AssertFailed(isAnother: keyType != certificateType, Load(certificateType, PrivateKeyPem(keyType)));
        }

        AssertFailed(isAnother: false, Load(certificateType, PrivateKeyPem(X25519)));
    }

    // LibreSSL files RSA and RSASSA-PSS as one type, and knows no other but EC.
    [TestMethod]
    [DataRow(Rsa, RsaPss, false)]
    [DataRow(RsaPss, Rsa, false)]
    [DataRow(Rsa, Ec, true)]
    [DataRow(RsaPss, Ec, true)]
    [DataRow(Ec, Rsa, true)]
    [DataRow(Ec, RsaPss, true)]
    [DataRow(Rsa, Ed25519, false)]
    [DataRow(Ec, MlDsa44, false)]
    [DataRow(Ec, Dsa, false)]
    public void OnLibreSsl_AKeyOfTheOtherTypeItKnows_IsExit58(string certificateType, string keyType, bool isAnother) =>
        AssertFailed(isAnother, Load(certificateType, PrivateKeyPem(keyType), matchesLibreSsl: true));

    [TestMethod]
    [DataRow("PKCS #1 RSA", Ec)]
    [DataRow("SEC 1 EC", Rsa)]
    [DataRow("traditional DSA", Rsa)]
    [DataRow("PKCS #8", Rsa)]
    public void AKeyInEveryUnencryptedForm_IsExit58AsPemAndAsDer(string form, string certificateType)
    {
        var (label, der) = KeyOf(form);

        AssertFailed(isAnother: true, Load(certificateType, PemEncoding.WriteString(label, der)));
        AssertFailed(isAnother: true, Load(certificateType, der, keyType: "DER"));
    }

    [TestMethod]
    [DataRow(Passphrase, true)]
    [DataRow("wrong", false)]
    [DataRow(null, false)]
    public void AnEncryptedKey_IsExit58OnlyOnceItIsDecrypted(string? passphrase, bool isAnother)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pkcs8 = key.ExportEncryptedPkcs8PrivateKeyPem(Passphrase, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000));

        AssertFailed(isAnother, Load(Rsa, pkcs8, passphrase));
        AssertFailed(isAnother, Load(Rsa, TraditionalEncryptedEcKey, passphrase));
    }

    [TestMethod]
    [DataRow("no key")]
    [DataRow("a label that is not the key's")]
    [DataRow("DER of no known form")]
    [DataRow("no DER")]
    public void AnUnreadableKey_IsExit43(string malformation)
    {
        byte[] threeIntegers = Encode(writer => WriteIntegers(writer, 3));
        var key = malformation switch
        {
            "no key" => "nothing",
            "a label that is not the key's" => PemEncoding.WriteString("RSA PRIVATE KEY", KeyOf("SEC 1 EC").Der),
            "DER of no known form" => PemEncoding.WriteString("DSA PRIVATE KEY", threeIntegers),
            _ => PemEncoding.WriteString("PRIVATE KEY", [1, 2, 3]),
        };

        AssertFailed(isAnother: false, Load(Ed25519, key));
    }

    // The type is judged before the BCL pairs the two, which would take an RSASSA-PSS key for an RSA certificate with the same modulus.
    [TestMethod]
    public void TheSameKeyPairUnderTheOtherRsaAlgorithm_IsExit58()
    {
        using var rsa = RSA.Create(2048);

        AssertFailed(isAnother: true, Load(CertificateFor(Rsa, rsa.ExportRSAPublicKey()), Encoding.ASCII.GetBytes(PrivateKeyPem(RsaPss, rsa.ExportRSAPrivateKey())), null, null, false));
        AssertFailed(isAnother: true, Load(CertificateFor(RsaPss, rsa.ExportRSAPublicKey()), Encoding.ASCII.GetBytes(rsa.ExportPkcs8PrivateKeyPem()), null, null, false));
    }

    private void AssertFailed(bool isAnother, (X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        var expected = isAnother
            ? (CurlExitCode.SslCertProblem, "Private key does not match the certificate public key")
            : (CurlExitCode.BadFunctionArgument, "unable to set private key file: '(memory blob)' type ");

        Diagnostics.Assert("failure", expected, (result.Failure?.ExitCode, result.Failure?.ErrorMessage));
        Assert.IsNull(result.Certificate);
        Assert.AreEqual(expected.Item1, result.Failure!.ExitCode);
        Assert.StartsWith(expected.Item2, result.Failure.ErrorMessage!);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(string certificateType, string keyPem, string? passphrase = null, bool matchesLibreSsl = false) =>
        Load(CertificateFor(certificateType, [1, 2, 3]), Encoding.ASCII.GetBytes(keyPem), null, passphrase, matchesLibreSsl);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(string certificateType, byte[] key, string keyType) =>
        Load(CertificateFor(certificateType, [1, 2, 3]), key, keyType, null, matchesLibreSsl: false);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(X509Certificate2 certificate, byte[] key, string? keyType, string? passphrase, bool matchesLibreSsl)
    {
        using (certificate)
        {
            return ClientCertificateLoader.LoadAsOpenSslBuild(
                new TlsClientOptions(
                    ClientCertificateBlob: Encoding.ASCII.GetBytes(certificate.ExportCertificatePem()),
                    PrivateKeyBlob: key,
                    PrivateKeyType: keyType,
                    Passphrase: passphrase),
                securityLevel: 0,
                matchesLibreSsl ? ClientCertificateLibrary.LibreSsl : ClientCertificateLibrary.OpenSsl);
        }
    }

    private static X509Certificate2 CertificateFor(string keyAlgorithm, byte[] publicKey)
    {
        using var issuerKey = RSA.Create(2048);
        var subjectPublicKey = new PublicKey(new Oid(keyAlgorithm), null, new AsnEncodedData(publicKey));
        return new CertificateRequest(new X500DistinguishedName("CN=client"), subjectPublicKey, HashAlgorithmName.SHA256).Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1]);
    }

    private static string PrivateKeyPem(string keyAlgorithm, byte[]? privateKey = null) =>
        PemEncoding.WriteString("PRIVATE KEY", PrivateKeyInfo(keyAlgorithm, privateKey ?? [4, 1, 0]));

    private static (string Label, byte[] Der) KeyOf(string form)
    {
        using var rsa = RSA.Create(2048);
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return form switch
        {
            "PKCS #1 RSA" => ("RSA PRIVATE KEY", rsa.ExportRSAPrivateKey()),
            "SEC 1 EC" => ("EC PRIVATE KEY", ec.ExportECPrivateKey()),
            "traditional DSA" => ("DSA PRIVATE KEY", Encode(writer => WriteIntegers(writer, 6))),
            _ => ("PRIVATE KEY", ec.ExportPkcs8PrivateKey()),
        };
    }

    private static byte[] PrivateKeyInfo(string keyAlgorithm, byte[] privateKey) => Encode(writer =>
    {
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(keyAlgorithm);
            }

            writer.WriteOctetString(privateKey);
        }
    });

    private static void WriteIntegers(AsnWriter writer, int count)
    {
        using (writer.PushSequence())
        {
            for (var value = 0; value < count; value++)
            {
                writer.WriteInteger(value);
            }
        }
    }

    private static byte[] Encode(Action<AsnWriter> write)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        write(writer);
        return writer.Encode();
    }
}

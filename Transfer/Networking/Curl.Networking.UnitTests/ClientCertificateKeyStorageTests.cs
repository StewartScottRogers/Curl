using System.Runtime.Versioning;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// On Windows the private key of a client certificate loaded from a file or from memory is never a file in the user's key folder,
/// as with curl's <c>PKCS12_NO_PERSIST_KEY</c> (BL-7586, ADR-2034).
/// </summary>
[TestClass]
public sealed class ClientCertificateKeyStorageTests
{
    private const string Passphrase = "secret";

    [TestMethod]
    [DataRow(true, X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.EphemeralKeySet)]
    [DataRow(false, X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet)]
    public void Pkcs12KeyStorageOn_KeepsTheKeyInMemoryOnWindowsAlone(bool isWindows, X509KeyStorageFlags expected) =>
        Assert.AreEqual(expected, ClientCertificateLoader.Pkcs12KeyStorageOn(isWindows));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [SupportedOSPlatform("windows")]
    [DataRow("RSA", "P12", true)]
    [DataRow("EC", "P12", true)]
    [DataRow("DSA", "P12", true)]
    [DataRow("RSA", "P12", false)]
    [DataRow("EC", "P12", false)]
    [DataRow("DSA", "P12", false)]
    [DataRow("RSA", "P12 with a further certificate", false)]
    [DataRow("RSA", "PEM", false)]
    [DataRow("EC", "PEM", false)]
    [DataRow("RSA", "PEM with --key", false)]
    [DataRow("EC", "PEM with --key", false)]
    [DataRow("RSA", "DER with --key", false)]
    [DataRow("RSA", "P12 blob", true)]
    [DataRow("EC", "PEM blob", true)]
    public void Load_OnWindows_KeepsThePrivateKeyInMemory(string algorithm, string source, bool matchesSchannelBuild)
    {
        using var key = KeyOf(algorithm);
        using var certificate = CertificateOf(key);
        var directory = Directory.CreateTempSubdirectory("curl-key-storage-");
        try
        {
            var options = OptionsFor(source, certificate, key, directory.FullName);

            var (loaded, failure) = ClientCertificateLoader.Load(options, matchesSchannelBuild, new FakeClientCertificateStore());

            Assert.IsNull(failure, failure?.ErrorMessage);
            using (loaded)
            using (var loadedKey = PrivateKeyOf(loaded!))
            {
                Assert.IsTrue(CngKeyOf(loadedKey).IsEphemeral, "the key is held in memory and in no file");
                Assert.IsNotEmpty(loadedKey.ExportPkcs8PrivateKey(), "TLS 1.0 and 1.1 read the key's private parameters");
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("RSA", SslProtocols.Tls12)]
    [DataRow("EC", SslProtocols.Tls12)]
    [DataRow("RSA", SslProtocols.Tls13)]
    [DataRow("EC", SslProtocols.Tls13)]
    public async Task AuthenticateAsClientAsync_OnWindows_PresentsACertificateWhoseKeyIsInMemory(string algorithm, SslProtocols version)
    {
        var (pkcs12, thumbprint) = ClientCertificateHandshake.ClientPkcs12(algorithm);
        var (client, server) = InMemoryDuplexStream.CreatePair();

        var result = await ClientCertificateHandshake.RunAsync(new TlsClientOptions(ClientCertificateBlob: pkcs12, CertificateType: "P12", Passphrase: ClientCertificateHandshake.Passphrase), version, client, server);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(thumbprint, result.ReceivedThumbprint);
    }

    private static TlsClientOptions OptionsFor(string source, X509Certificate2 certificate, AsymmetricAlgorithm key, string directory)
    {
        var certificatePem = certificate.ExportCertificatePem();
        var keyPem = key.ExportPkcs8PrivateKeyPem();
        string Write(string name, byte[] contents)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, contents);
            return path;
        }

        return source switch
        {
            "P12" => new(ClientCertificate: Write("client.p12", Pkcs12Of(certificate, key)), CertificateType: "P12", Passphrase: Passphrase),
            "P12 with a further certificate" => new(ClientCertificate: Write("client.p12", Pkcs12Of(certificate, key, FurtherCertificateBag())), CertificateType: "P12", Passphrase: Passphrase),
            "P12 blob" => new(ClientCertificateBlob: Pkcs12Of(certificate, key), CertificateType: "P12", Passphrase: Passphrase),
            "PEM" => new(ClientCertificate: Write("client.pem", Encoding.ASCII.GetBytes(certificatePem + "\n" + keyPem))),
            "PEM blob" => new(ClientCertificateBlob: Encoding.ASCII.GetBytes(certificatePem + "\n" + keyPem)),
            "PEM with --key" => new(ClientCertificate: Write("client.pem", Encoding.ASCII.GetBytes(certificatePem)), PrivateKey: Write("client.key", Encoding.ASCII.GetBytes(keyPem))),
            _ => new(
                ClientCertificate: Write("client.der", certificate.RawData),
                CertificateType: "DER",
                PrivateKey: Write("client.key", key.ExportPkcs8PrivateKey()),
                PrivateKeyType: "DER"),
        };
    }

    private static byte[] Pkcs12Of(X509Certificate2 certificate, AsymmetricAlgorithm key, params byte[][] furtherBags) => Pkcs12FileBuilder.WithMac(
        Passphrase,
        Pkcs12FileBuilder.Safe([Pkcs12FileBuilder.WithLocalKeyId(Pkcs12FileBuilder.CertificateBag(certificate)), .. furtherBags]),
        Pkcs12FileBuilder.Safe(Pkcs12FileBuilder.WithLocalKeyId(Pkcs12FileBuilder.KeyBag(key.ExportPkcs8PrivateKey()))));

    private static byte[] FurtherCertificateBag()
    {
        using var key = KeyOf("EC");
        using var certificate = CertificateOf(key);
        return Pkcs12FileBuilder.CertificateBag(certificate);
    }

    private static AsymmetricAlgorithm KeyOf(string algorithm) => algorithm switch
    {
        "RSA" => RSA.Create(2048),
        "EC" => ECDsa.Create(ECCurve.NamedCurves.nistP256),
        _ => DSA.Create(2048),
    };

    private static X509Certificate2 CertificateOf(AsymmetricAlgorithm key)
    {
        using var issuer = RSA.Create(2048);
        var publicKey = PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);
        return new CertificateRequest(new X500DistinguishedName("CN=client"), publicKey, HashAlgorithmName.SHA256).Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuer, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1]);
    }

    [SupportedOSPlatform("windows")]
    private static CngKey CngKeyOf(AsymmetricAlgorithm key) => key switch
    {
        RSACng rsa => rsa.Key,
        ECDsaCng ecdsa => ecdsa.Key,
        _ => ((DSACng)key).Key,
    };

    private static AsymmetricAlgorithm PrivateKeyOf(X509Certificate2 certificate) =>
        (AsymmetricAlgorithm?)certificate.GetRSAPrivateKey() ?? (AsymmetricAlgorithm?)certificate.GetECDsaPrivateKey() ?? certificate.GetDSAPrivateKey()!;
}

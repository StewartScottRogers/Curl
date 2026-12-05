using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins that <see cref="ClientCertificateLoader" /> loads the certificate and key curl's
/// <c>CURLOPT_SSLCERT_BLOB</c> and <c>CURLOPT_SSLKEY_BLOB</c> hand it from memory, in the formats
/// <c>--cert-type</c> and <c>--key-type</c> name (BL-6300).
/// </summary>
[TestClass]
public sealed class ClientCertificateLoaderBlobTests
{
    private const string Passphrase = "secret";

    private static byte[] Ascii(string text) => Encoding.UTF8.GetBytes(text);

    private static (X509Certificate2 Certificate, RSA Key) NewIdentity()
    {
        var rsa = RSA.Create(2048);
        var certificate = new CertificateRequest("CN=blob-client", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return (certificate, rsa);
    }

    private static void AssertLoadedWithKey((X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        Assert.IsNull(result.Failure, result.Failure?.ErrorMessage);
        using (result.Certificate)
        {
            Assert.AreEqual("CN=blob-client", result.Certificate!.Subject);
            Assert.IsTrue(result.Certificate.HasPrivateKey);
        }
    }

    private static void AssertFailed((X509Certificate2? Certificate, ConnectResult? Failure) result, int exitCode, string messagePart)
    {
        Assert.IsNull(result.Certificate);
        Assert.IsNotNull(result.Failure);
        Assert.AreEqual(exitCode, (int)result.Failure.ExitCode);
        StringAssert.Contains(result.Failure.ErrorMessage, messagePart);
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_PemCertificateAndKeyBlobs_LoadsTheCertificateWithItsKey()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(ClientCertificateBlob: Ascii(certificate.ExportCertificatePem()), PrivateKeyBlob: Ascii(key.ExportPkcs8PrivateKeyPem()));

            AssertLoadedWithKey(ClientCertificateLoader.LoadAsOpenSslBuild(options));
        }
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_PemCertificateBlobHoldingItsKey_ReadsTheKeyFromTheSameBytes()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(ClientCertificateBlob: Ascii(certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem()));

            AssertLoadedWithKey(ClientCertificateLoader.LoadAsOpenSslBuild(options));
        }
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_DerCertificateAndKeyBlobs_LoadsTheCertificateWithItsKey()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(
                ClientCertificateBlob: certificate.RawData,
                PrivateKeyBlob: key.ExportPkcs8PrivateKey(),
                CertificateType: "DER",
                PrivateKeyType: "DER");

            AssertLoadedWithKey(ClientCertificateLoader.LoadAsOpenSslBuild(options));
        }
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_Pkcs12CertificateBlob_LoadsTheCertificateWithItsKey()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(ClientCertificateBlob: certificate.Export(X509ContentType.Pkcs12, Passphrase), CertificateType: "P12", Passphrase: Passphrase);

            AssertLoadedWithKey(ClientCertificateLoader.LoadAsOpenSslBuild(options));
        }
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_BytesThatAreNotPkcs12_FailsWithExit58NamingTheMemoryBlob()
    {
        var options = new TlsClientOptions(ClientCertificateBlob: Ascii("not pkcs12"), CertificateType: "P12");

        AssertFailed(ClientCertificateLoader.LoadAsOpenSslBuild(options), 58, "(memory blob)");
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_PemBlobWithNoCertificate_FailsWithExit58NamingTheMemoryBlob()
    {
        var options = new TlsClientOptions(ClientCertificateBlob: Ascii("nothing here"));

        AssertFailed(ClientCertificateLoader.LoadAsOpenSslBuild(options), 58, "could not load PEM client certificate from (memory blob)");
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_DerBlobThatIsNoCertificate_FailsWithExit58NamingTheMemoryBlob()
    {
        var options = new TlsClientOptions(ClientCertificateBlob: new byte[] { 0x30, 0x03, 0x01, 0x01, 0x00 }, CertificateType: "DER");

        AssertFailed(ClientCertificateLoader.LoadAsOpenSslBuild(options), 58, "(memory blob)");
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_UnknownCertificateType_FailsWithExit43()
    {
        var options = new TlsClientOptions(ClientCertificateBlob: Ascii("x"), CertificateType: "XYZ");

        AssertFailed(ClientCertificateLoader.LoadAsOpenSslBuild(options), 43, "XYZ");
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_KeyBlobThatDoesNotMatch_FailsWithExit43NamingTheMemoryBlob()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(ClientCertificateBlob: Ascii(certificate.ExportCertificatePem()), PrivateKeyBlob: Ascii("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----\n"));

            AssertFailed(ClientCertificateLoader.LoadAsOpenSslBuild(options), 43, "unable to set private key file: '(memory blob)'");
        }
    }

    [TestMethod]
    public void Load_ABlobWithAutomaticChoiceOnTheSchannelBuild_UsesTheBlobNotTheStore()
    {
        var (certificate, key) = NewIdentity();
        using (certificate)
        using (key)
        {
            var options = new TlsClientOptions(
                ClientCertificate: "ignored.p12",
                ClientCertificateBlob: Ascii(certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem()),
                AutoClientCertificate: true);

            AssertLoadedWithKey(ClientCertificateLoader.Load(options, matchesSchannelBuild: true, new FakeClientCertificateStore(), DateTimeOffset.UtcNow));
        }
    }

    [TestMethod]
    public void VerificationKey_DiffersByTheClientCertificateAndKeyBlobs()
    {
        string none = SslStreamSessionPartitions.VerificationKey(new TlsClientOptions());
        string certificate = SslStreamSessionPartitions.VerificationKey(new TlsClientOptions(ClientCertificateBlob: new byte[] { 1 }));
        string both = SslStreamSessionPartitions.VerificationKey(new TlsClientOptions(ClientCertificateBlob: new byte[] { 1 }, PrivateKeyBlob: new byte[] { 2 }));

        Assert.AreNotEqual(none, certificate);
        Assert.AreNotEqual(certificate, both);
    }
}

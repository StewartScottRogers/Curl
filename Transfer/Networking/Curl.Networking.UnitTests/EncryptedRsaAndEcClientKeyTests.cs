using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// BL-7331, measured with curl 8.24.0: an RSA or EC <c>--key</c> in an <c>ENCRYPTED PRIVATE KEY</c> block is used under each cipher of
/// OpenSSL's default provider, and in the Windows build over HTTP/3 under each cipher of LibreSSL. A wrong passphrase, or a cipher the
/// library does not have, is exit 43.
/// </summary>
[TestClass]
public sealed class EncryptedRsaAndEcClientKeyTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedRsaAndEcKeys.OfDefaultProvider), typeof(OpenSslEncryptedRsaAndEcKeys))]
    public void AKeyUnderACipherOfTheDefaultProvider_IsUsedByOpenSsl(string cipher, string certificate, string key)
    {
        AssertUsed(cipher, certificate, Load(certificate, key, OpenSslEncryptedRsaAndEcKeys.Passphrase, ClientCertificateLibrary.OpenSsl));
    }

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedRsaAndEcKeys.OfDefaultProvider), typeof(OpenSslEncryptedRsaAndEcKeys))]
    public void AWrongPassphrase_IsExit43(string cipher, string certificate, string key)
    {
        AssertExit43(cipher, Load(certificate, key, "wrong", ClientCertificateLibrary.OpenSsl));
        AssertExit43(cipher, Load(certificate, key, "wrong", ClientCertificateLibrary.LibreSsl));
    }

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedRsaAndEcKeys.OfDefaultProvider), typeof(OpenSslEncryptedRsaAndEcKeys))]
    public void LibreSsl_UsesEachButAria(string cipher, string certificate, string key)
    {
        var result = Load(certificate, key, OpenSslEncryptedRsaAndEcKeys.Passphrase, ClientCertificateLibrary.LibreSsl);

        if (cipher.StartsWith("ARIA", StringComparison.Ordinal))
        {
            AssertExit43(cipher, result);
        }
        else
        {
            AssertUsed(cipher, certificate, result);
        }
    }

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedRsaAndEcKeys.OfLegacyProvider), typeof(OpenSslEncryptedRsaAndEcKeys))]
    public void AKeyUnderACipherOfTheLegacyProvider_IsUsedByLibreSslAlone(string cipher, string certificate, string key)
    {
        AssertExit43(cipher, Load(certificate, key, OpenSslEncryptedRsaAndEcKeys.Passphrase, ClientCertificateLibrary.OpenSsl));
        AssertUsed(cipher, certificate, Load(certificate, key, OpenSslEncryptedRsaAndEcKeys.Passphrase, ClientCertificateLibrary.LibreSsl));
    }

    [TestMethod]
    [DataRow(ClientCertificateLibrary.OpenSsl)]
    [DataRow(ClientCertificateLibrary.LibreSsl)]
    public void ABlockThatIsNoEncryptedKey_IsExit43(object library)
    {
        AssertExit43("none", Load(OpenSslEncryptedRsaAndEcKeys.RsaCertificate, "BAEA", OpenSslEncryptedRsaAndEcKeys.Passphrase, (ClientCertificateLibrary)library));
    }

    private void AssertUsed(string cipher, string certificate, (X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        Diagnostics.Assert($"{cipher} failure", null, result.Failure?.ErrorMessage);
        Assert.IsNull(result.Failure);
        using var loaded = result.Certificate!;
        Assert.AreEqual(certificate, Convert.ToBase64String(loaded.RawData));

        // The BCL pairs a certificate only with a key of its own; signing shows the key is there.
        using var rsa = loaded.GetRSAPrivateKey();
        using var ec = loaded.GetECDsaPrivateKey();
        Assert.IsNotNull(rsa?.SignData([1], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1) ?? ec?.SignData([1], HashAlgorithmName.SHA256));
    }

    private void AssertExit43(string cipher, (X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        var expected = (CurlExitCode.BadFunctionArgument, "unable to set private key file: '(memory blob)' type PEM");

        Diagnostics.Assert($"{cipher} failure", expected, (result.Failure?.ExitCode, result.Failure?.ErrorMessage));
        Assert.IsNull(result.Certificate);
        Assert.AreEqual(expected.Item1, result.Failure!.ExitCode);
        Assert.AreEqual(expected.Item2, result.Failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(string certificate, string key, string passphrase, ClientCertificateLibrary library) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(
                ClientCertificateBlob: Pem("CERTIFICATE", certificate),
                PrivateKeyBlob: Pem("ENCRYPTED PRIVATE KEY", key),
                Passphrase: passphrase),
            securityLevel: 0,
            library);

    private static byte[] Pem(string label, string base64) => Encoding.ASCII.GetBytes(PemEncoding.WriteString(label, Convert.FromBase64String(base64)));
}

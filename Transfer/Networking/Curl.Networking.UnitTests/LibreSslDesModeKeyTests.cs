using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// BL-7386: a <c>--key</c> under DES in ECB, OFB or CFB mode, which curl 8.24.0 uses with LibreSSL (measured over HTTP/3 on Windows)
/// and refuses with OpenSSL. The keys are throwaway EC ones that <c>openssl pkcs8 -topk8 -v2 des-...</c> encrypted.
/// </summary>
[TestClass]
public sealed class LibreSslDesModeKeyTests
{
    private const string Certificate = """
        -----BEGIN CERTIFICATE-----
        MIIBcDCCARWgAwIBAgIUdD6/q/6Xepvl0j+qe9ZpEaz844EwCgYIKoZIzj0EAwIw
        DTELMAkGA1UEAwwCZWMwHhcNMjYxMjI3MDQ1MTI2WhcNMjYxMjMwMDQ1MTI2WjAN
        MQswCQYDVQQDDAJlYzBZMBMGByqGSM49AgEGCCqGSM49AwEHA0IABPs7KaSLWWCe
        CxhcdZM36sX4LYsHJq8XCfucac6C+dLW/txvp/epGagPkDRdL7TL70Nud+SPScgE
        +plIJZJhoBmjUzBRMB0GA1UdDgQWBBQtkBroZ1IXbqXalzFJxs6y6AG7SjAfBgNV
        HSMEGDAWgBQtkBroZ1IXbqXalzFJxs6y6AG7SjAPBgNVHRMBAf8EBTADAQH/MAoG
        CCqGSM49BAMCA0kAMEYCIQCZM58tPYYqtcHI3bNnXYNAiwzow6FkT4DZffwCcQOx
        pAIhAMdUVGBUSkyeZjVZNXVxIp8grpuEGhJAt+0fwNgNgGzu
        -----END CERTIFICATE-----
        """;

    private const string KeyUnderDesEcb = """
        -----BEGIN ENCRYPTED PRIVATE KEY-----
        MIHgMEsGCSqGSIb3DQEFDTA+MDEGCSqGSIb3DQEFDDAkBBAztvwQTJayaYWUjJW/
        ESs9AgIIADAMBggqhkiG9w0CCQUAMAkGBSsOAwIGBAAEgZAtRgGBkp6WSYqmY/cR
        ih3My34Z+FpXWoc1HM3DLsaiieUu+sxuqYUhgXhqkrpX3HMB4ld0RUnuOCo4xaKy
        Neg2mzcSfs5t2qi7yHNWOHhDrp7ZRxUwTnMUATr7d2kjuiU8VnWuRCQEUKZpPit8
        dFngekyL3OdMMvOrMIj9fthQYgIp5+6SGjtX2nYiudBe16g=
        -----END ENCRYPTED PRIVATE KEY-----
        """;

    private const string KeyUnderDesOfb = """
        -----BEGIN ENCRYPTED PRIVATE KEY-----
        MIHiMFMGCSqGSIb3DQEFDTBGMDEGCSqGSIb3DQEFDDAkBBARA2eHbC3UzmBDp1a8
        eb7dAgIIADAMBggqhkiG9w0CCQUAMBEGBSsOAwIIBAi6uF25OMyPewSBiqdAW9c5
        0Uoe1ZKJPkVdoNh5n2djwZuhuBMVoZf9tP+6Z665BrjMf5kLfPCmgHZCzuqhDSan
        0/xN+LPUt2FXwah/mMeidvHLa+mdA+pz3tXyb5ALo0Mzv5pMO980D0mcDGe0WNtj
        FSeUAVcnnnxv3VMl+tDAmDMWuNkD07cgNn1Reab+llhcc/5kbg==
        -----END ENCRYPTED PRIVATE KEY-----
        """;

    private const string KeyUnderDesCfb = """
        -----BEGIN ENCRYPTED PRIVATE KEY-----
        MIHiMFMGCSqGSIb3DQEFDTBGMDEGCSqGSIb3DQEFDDAkBBCy5ojmfrdJYo945Y5v
        nhFgAgIIADAMBggqhkiG9w0CCQUAMBEGBSsOAwIJBAjfXzBZZ+n7vQSBinzerIFF
        yCDB/hu20o8Nv5PsqebD4qKn72cvb/p2XElRi/j7+LDhE1VCMyFWaRrR6pKgtBfl
        76/r+DhRqqe4yR4fkcOmVSCdFhy5wtGMyJYNvMeY+DBEKoEy/YsLV5SP/OkVDP8C
        RZ9JJ1lLoUCTVB9Z8vNXx2zsKuL6Bo742hfKgdYBVSSolf26TQ==
        -----END ENCRYPTED PRIVATE KEY-----
        """;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-des-mode-key-" + Guid.NewGuid().ToString("N"));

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
    [DataRow("ECB", KeyUnderDesEcb)]
    [DataRow("OFB", KeyUnderDesOfb)]
    [DataRow("CFB", KeyUnderDesCfb)]
    public void WhereLibreSslIsMatched_TheKeyIsUsed(string mode, string keyPem)
    {
        var (loaded, failure) = Load(mode, keyPem, ClientCertificateLibrary.LibreSsl);

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        using (var key = loaded!.GetECDsaPrivateKey())
        using (var publicKey = loaded!.GetECDsaPublicKey())
        {
            byte[] signed = [1, 2, 3];
            Assert.IsTrue(publicKey!.VerifyData(signed, key!.SignData(signed, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256));
        }
    }

    [TestMethod]
    [DataRow("ECB", KeyUnderDesEcb)]
    [DataRow("OFB", KeyUnderDesOfb)]
    [DataRow("CFB", KeyUnderDesCfb)]
    public void WhereOpenSslIsMatched_TheKeyIsRefused(string mode, string keyPem)
    {
        var (loaded, failure) = Load(mode, keyPem, ClientCertificateLibrary.OpenSsl);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, failure?.ExitCode);
    }

    private (System.Security.Cryptography.X509Certificates.X509Certificate2? Certificate, ConnectResult? Failure) Load(
        string mode,
        string keyPem,
        ClientCertificateLibrary library)
    {
        Directory.CreateDirectory(_directory);
        var certificatePath = Path.Combine(_directory, "client.pem");
        var keyPath = Path.Combine(_directory, "client.key");
        File.WriteAllText(certificatePath, Certificate);
        File.WriteAllText(keyPath, keyPem);

        var result = ClientCertificateLoader.LoadAsOpenSslBuild(certificatePath, "secret", keyPath, "PEM", "PEM", library: library);

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("DES mode, library", (mode, library));
        diagnostics.Act("failure", result.Failure?.ErrorMessage);
        diagnostics.Assert("exit code", "as curl 8.24.0", result.Failure?.ExitCode);
        return result;
    }
}

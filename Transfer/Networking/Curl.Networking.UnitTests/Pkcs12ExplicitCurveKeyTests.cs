using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7377: a PKCS#12 certificate whose EC key spells out its curve's parameters, which curl 8.24.0 sends on Linux. The files are
/// <c>openssl ecparam -genkey -param_enc explicit</c> throwaway keys that <c>openssl pkcs12 -export</c> wrote.
/// </summary>
[TestClass]
public sealed class Pkcs12ExplicitCurveKeyTests
{
    private const string P256 = """
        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
        """;

    private const string P384 = """
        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
        BdMECP+BTHvgGQQ4AgIIAA==
        """;

    private const string P521 = """
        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
        """;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-explicit-curve-" + Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public void DeleteFiles()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    // macOS imports no key for these certificates, so Curl keeps the key and signs with it itself (BL-7693).
    [TestMethod]
    [OSCondition(OperatingSystems.OSX)]
    [DataRow(P256)]
    [DataRow(P384)]
    [DataRow(P521)]
    public void TheKey_OnMacOs_IsKeptToSignWith(string file)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, Convert.FromBase64String(file));

        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, "secret", null, "P12", null);

        TestDiagnostics.For(TestContext).Act("failure", failure?.ErrorMessage);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.IsInstanceOfType<HandBuiltKeyCertificate>(loaded);
        }
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void WithEcKeyTheSystemRefused_AnEcKey_IsKeptOnlyForItsOwnCertificate(bool isTheKeysOwn, bool isKept)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=client", isTheKeysOwn ? key : other, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        var (loaded, failure) = ClientCertificateLoader.WithEcKeyTheSystemRefused([certificate], FileHolding(key), 0, (null, null));

        TestDiagnostics.For(TestContext).Assert("key kept", isKept, loaded is HandBuiltKeyCertificate);
        Assert.AreEqual(isKept, loaded is HandBuiltKeyCertificate);
        Assert.IsNull(failure);
        loaded?.Dispose();
    }

    [TestMethod]
    public void WithEcKeyTheSystemRefused_AKeyThatIsNoEcKey_LeavesTheRefusal()
    {
        using var key = RSA.Create(2048);

        var (loaded, failure) = ClientCertificateLoader.WithEcKeyTheSystemRefused([], FileHolding(key), 0, (null, null));

        TestDiagnostics.For(TestContext).Assert("certificate", null, loaded);
        Assert.IsNull(loaded);
        Assert.IsNull(failure);
    }

    // A decrypted PKCS#12 file holding the key alone.
    private static byte[] FileHolding(AsymmetricAlgorithm key) => FileOf(Safe(KeyBag(key.ExportPkcs8PrivateKey())));

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(P256)]
    [DataRow(P384)]
    [DataRow(P521)]
    public void TheKey_IsLoadedUnderItsNamedCurveAndSignsForItsCertificate(string file)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, Convert.FromBase64String(file));

        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, "secret", null, "P12", null);

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Act("failure", failure?.ErrorMessage);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        using (var key = loaded!.GetECDsaPrivateKey())
        using (var publicKey = loaded!.GetECDsaPublicKey())
        {
            var isNamed = key!.ExportParameters(includePrivateParameters: false).Curve.IsNamed;
            diagnostics.Assert("named curve", true, isNamed);
            Assert.IsTrue(isNamed);
            byte[] signed = [1, 2, 3];
            Assert.IsTrue(publicKey!.VerifyData(signed, key.SignData(signed, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256));
        }
    }

    [TestMethod]
    public void Named_BytesThatSpellOutNoCurveItKnows_AreLeftAsTheyAre()
    {
        using var named = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var rsa = RSA.Create(2048);
        byte[] otherOrder = Sequence(
            Encode(writer => writer.WriteInteger(0)),
            Sequence(
                ObjectIdentifier("1.2.840.10045.2.1"),
                Sequence(Encode(writer => writer.WriteInteger(1)), Sequence(), Sequence(), OctetString([4]), Encode(writer => writer.WriteInteger(7)))),
            OctetString([1]));

        foreach (byte[] privateKeyInfo in (byte[][])[named.ExportPkcs8PrivateKey(), rsa.ExportPkcs8PrivateKey(), otherOrder, [1, 2, 3]])
        {
            CollectionAssert.AreEqual(privateKeyInfo, Pkcs12EcKeyCurve.Named(privateKeyInfo));
        }
    }
}

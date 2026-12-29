using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Conformance;

/// <summary>
/// Pins what <see cref="TlsServerCertificateKeys"/> does about the key file a PKCS#12 reload saves on Windows (BL-6295):
/// the reloaded certificate keeps a usable key, and <c>DeleteKeyFiles</c> removes the file it saved.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed class TlsServerCertificateKeysTests
{
    /// <summary>Deletes the key files of the certificates no test disposed, before the test runner ends the process (BL-7586).</summary>
    [AssemblyCleanup]
    public static void DeleteKeyFilesAfterTheLastTest() => TlsServerCertificateKeys.DeleteSharedKeyFiles();

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void DeleteKeyFiles_AfterReloadingAnRsaCertificate_DeletesItsKeyFile()
    {
        using X509Certificate2 created = CreateRsaCertificate();
        TlsServerCertificateKeys keys = new(savesKeyFiles: true);
        using X509Certificate2 reloaded = keys.Reload(created);
        (string name, CngProvider provider) = SavedKey(reloaded);
        Assert.IsTrue(CngKey.Exists(name, provider), "The reload saves a key file on Windows.");

        keys.DeleteKeyFiles();

        Assert.IsFalse(CngKey.Exists(name, provider));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void DeleteKeyFiles_AfterReloadingAnEcdsaCertificate_DeletesItsKeyFile()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256);
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        TlsServerCertificateKeys keys = new(savesKeyFiles: true);
        using X509Certificate2 reloaded = keys.Reload(created);
        using ECDsa reloadedKey = reloaded.GetECDsaPrivateKey()!;
        using CngKey saved = ((ECDsaCng)reloadedKey).Key;
        string name = saved.UniqueName!;
        CngProvider provider = saved.Provider!;
        Assert.IsTrue(CngKey.Exists(name, provider));

        keys.DeleteKeyFiles();

        Assert.IsFalse(CngKey.Exists(name, provider));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void DeleteKeyFiles_WhenTheKeyFileIsAlreadyGone_SkipsIt()
    {
        using X509Certificate2 created = CreateRsaCertificate();
        TlsServerCertificateKeys keys = new(savesKeyFiles: true);
        using X509Certificate2 reloaded = keys.Reload(created);
        (string name, CngProvider provider) = SavedKey(reloaded);
        using (CngKey existing = CngKey.Open(name, provider))
        {
            existing.Delete();
        }

        keys.DeleteKeyFiles();

        Assert.IsFalse(CngKey.Exists(name, provider));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Reload_OfACertificateWithoutAPrivateKey_RemembersNothing()
    {
        using X509Certificate2 created = CreateRsaCertificate();
        using X509Certificate2 publicOnly = X509CertificateLoader.LoadCertificate(created.RawData);
        TlsServerCertificateKeys keys = new(savesKeyFiles: true);

        using X509Certificate2 reloaded = keys.Reload(publicOnly);
        keys.DeleteKeyFiles();

        Assert.IsFalse(reloaded.HasPrivateKey);
    }

    [TestMethod]
    public void DeleteKeyFiles_WhenTheLoadSavesNoKeyFiles_DeletesNothing()
    {
        using X509Certificate2 created = CreateRsaCertificate();
        TlsServerCertificateKeys keys = new(savesKeyFiles: false);
        using X509Certificate2 reloaded = keys.Reload(created);

        keys.DeleteKeyFiles();

        using RSA? key = reloaded.GetRSAPrivateKey();
        Assert.IsNotNull(key, "The reloaded certificate keeps a key it can sign with.");
        Assert.IsTrue(key.SignData([1, 2, 3], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).Length > 0);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void DeleteKeyFilesAtProcessExit_DeletesTheRememberedKeyFiles()
    {
        using X509Certificate2 created = CreateRsaCertificate();
        TlsServerCertificateKeys keys = new(savesKeyFiles: true);
        using X509Certificate2 reloaded = keys.Reload(created);
        (string name, CngProvider provider) = SavedKey(reloaded);

        keys.DeleteKeyFilesAtProcessExit(sender: null, EventArgs.Empty);

        Assert.IsFalse(CngKey.Exists(name, provider));
    }

    [TestMethod]
    public void Load_ReturnsACertificateWithAUsablePrivateKey()
    {
        using X509Certificate2 created = CreateRsaCertificate();

        using X509Certificate2 loaded = TlsServerCertificateKeys.Load(created);

        Assert.IsTrue(loaded.HasPrivateKey);
        Assert.AreEqual(created.Thumbprint, loaded.Thumbprint);
    }

    private static (string Name, CngProvider Provider) SavedKey(X509Certificate2 certificate)
    {
        using RSA key = certificate.GetRSAPrivateKey()!;
        using CngKey saved = ((RSACng)key).Key;
        return (saved.UniqueName!, saved.Provider!);
    }

    private static X509Certificate2 CreateRsaCertificate()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}

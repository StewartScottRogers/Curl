using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Conformance;

/// <summary>
/// Reloads a stand-in's server certificate through PKCS#12 so Windows Schannel can use its private key, and deletes
/// the key file that reload saves in <c>%APPDATA%\Microsoft\Crypto\Keys</c>: at the latest when the process exits (BL-6295), and
/// for a test project that calls <see cref="DeleteSharedKeyFiles" /> after its last test, then (BL-7586).
/// </summary>
/// <remarks>
/// Windows saves a PKCS#12 key as a file and nothing removes it, so every certificate a test loaded left one behind.
/// Off Windows the reload makes no key file and nothing is deleted. A test runner may end its test process soon after the last
/// test, before the deleting at process exit is done, which left some of the files of certificates no test disposes.
/// </remarks>
public sealed class TlsServerCertificateKeys
{
    private static readonly TlsServerCertificateKeys SharedInstance = CreateDeletingAtProcessExit();

    private readonly List<(string Name, CngProvider Provider)> savedKeys = [];

    [SupportedOSPlatformGuard("windows")]
    private readonly bool savesKeyFiles;

    /// <summary>Creates a registry of the keys it saves.</summary>
    /// <param name="savesKeyFiles">Whether loading a PKCS#12 saves a key file, which is so on Windows only.</param>
    public TlsServerCertificateKeys(bool savesKeyFiles) => this.savesKeyFiles = savesKeyFiles;

    /// <summary>Reloads a certificate through PKCS#12 and deletes its key file when the process exits.</summary>
    /// <param name="withKey">The certificate with its private key, usually an ephemeral one; it stays the caller's to dispose.</param>
    /// <returns>A copy whose key Schannel can use; the caller disposes it.</returns>
    public static X509Certificate2 Load(X509Certificate2 withKey) => SharedInstance.Reload(withKey);

    /// <summary>Deletes every key file <see cref="Load" /> saved in this process; a key already gone is skipped.</summary>
    public static void DeleteSharedKeyFiles() => SharedInstance.DeleteKeyFiles();

    /// <summary>Reloads a certificate through PKCS#12 and remembers its key file for <see cref="DeleteKeyFiles" />.</summary>
    /// <param name="withKey">The certificate with its private key; it stays the caller's to dispose.</param>
    /// <returns>A copy whose key Schannel can use; the caller disposes it.</returns>
    public X509Certificate2 Reload(X509Certificate2 withKey)
    {
        X509Certificate2 reloaded = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), password: null);
        if (savesKeyFiles)
        {
            Remember(reloaded);
        }

        return reloaded;
    }

    /// <summary>Deletes every key file this registry remembers; a key already gone is skipped.</summary>
    public void DeleteKeyFiles()
    {
        if (!savesKeyFiles)
        {
            return;
        }

        lock (savedKeys)
        {
            foreach ((string name, CngProvider provider) in savedKeys)
            {
                Delete(name, provider);
            }

            savedKeys.Clear();
        }
    }

    private static TlsServerCertificateKeys CreateDeletingAtProcessExit()
    {
        TlsServerCertificateKeys keys = new(OperatingSystem.IsWindows());
        AppDomain.CurrentDomain.ProcessExit += keys.DeleteKeyFilesAtProcessExit;
        return keys;
    }

    [SupportedOSPlatform("windows")]
    private static void Delete(string name, CngProvider provider)
    {
        try
        {
            using CngKey key = CngKey.Open(name, provider);
            key.Delete();
        }
        catch (CryptographicException)
        {
            // Already deleted: nothing is left to remove.
        }
    }

    internal void DeleteKeyFilesAtProcessExit(object? sender, EventArgs arguments) => DeleteKeyFiles();

    [SupportedOSPlatform("windows")]
    private void Remember(X509Certificate2 certificate)
    {
        if (NameOfSavedKey(certificate) is { } saved)
        {
            lock (savedKeys)
            {
                savedKeys.Add(saved);
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static (string Name, CngProvider Provider)? NameOfSavedKey(X509Certificate2 certificate)
    {
        using RSA? rsa = certificate.GetRSAPrivateKey();
        if (rsa is RSACng rsaCng)
        {
            return NameAndProvider(rsaCng.Key);
        }

        using ECDsa? ecdsa = certificate.GetECDsaPrivateKey();
        return ecdsa is ECDsaCng ecdsaCng ? NameAndProvider(ecdsaCng.Key) : null;
    }

    [SupportedOSPlatform("windows")]
    private static (string Name, CngProvider Provider) NameAndProvider(CngKey key)
    {
        using (key)
        {
            return (key.UniqueName!, key.Provider!);
        }
    }
}

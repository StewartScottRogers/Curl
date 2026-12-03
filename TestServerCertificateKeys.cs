// Shared test helper, linked into every .UnitTests and .IntegrationTests project by
// Directory.Build.props (BL-6295). Windows Schannel cannot serve or present a certificate
// whose private key is ephemeral, so a test reloads its certificate through PKCS#12, and a
// reload with the default flags saves the key as a file in
// %APPDATA%\Microsoft\Crypto\Keys. Nothing removed those files; one machine held 156,600 of
// them. Persist() reloads the certificate the same way and deletes that key file when the
// test process exits, so a test run leaves the folder as it found it. Off Windows the
// reload makes no key file and nothing is deleted.
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Testing;

/// <summary>Gives a test certificate a key the platform's TLS stack can use, and deletes the key file at process exit.</summary>
internal static class TestServerCertificateKeys
{
    private static readonly List<(string Name, CngProvider Provider)> PersistedKeys = [];

    static TestServerCertificateKeys() => AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteKeys();

    /// <summary>Reloads <paramref name="withKey" /> through PKCS#12 so Schannel can use its key; the key file goes at process exit.</summary>
    /// <param name="withKey">A certificate with a private key, usually ephemeral; it stays the caller's to dispose.</param>
    /// <param name="flags">How to load the key; <see cref="X509KeyStorageFlags.Exportable" /> for a test that exports it again.</param>
    /// <returns>A copy whose key the platform can use; the caller disposes it.</returns>
    internal static X509Certificate2 Persist(X509Certificate2 withKey, X509KeyStorageFlags flags = X509KeyStorageFlags.DefaultKeySet)
    {
        X509Certificate2 reloaded = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), password: null, flags);
        if (OperatingSystem.IsWindows())
        {
            Remember(reloaded);
        }

        return reloaded;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void Remember(X509Certificate2 certificate)
    {
        using RSA? rsa = certificate.GetRSAPrivateKey();
        using ECDsa? ecdsa = rsa is null ? certificate.GetECDsaPrivateKey() : null;
        using CngKey? key = (rsa as RSACng)?.Key ?? (ecdsa as ECDsaCng)?.Key;
        if (key?.UniqueName is { } name)
        {
            lock (PersistedKeys)
            {
                PersistedKeys.Add((name, key.Provider!));
            }
        }
    }

    private static void DeleteKeys()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        lock (PersistedKeys)
        {
            foreach ((string name, CngProvider provider) in PersistedKeys)
            {
                try
                {
                    using CngKey key = CngKey.Open(name, provider);
                    key.Delete();
                }
                catch (CryptographicException)
                {
                    // Already gone: nothing is left to delete.
                }
            }

            PersistedKeys.Clear();
        }
    }
}

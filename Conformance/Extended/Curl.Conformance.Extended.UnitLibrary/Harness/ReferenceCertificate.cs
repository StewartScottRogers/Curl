using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Conformance.Extended.Harness;

/// <summary>
/// Gives the server certificates TLS routes present, one per host name for the life of the process; curl accepts them
/// under <c>-k</c>.
/// </summary>
/// <remarks>
/// .NET caches a TLS server credential per certificate thumbprint for the whole process, and shrinks that cache each
/// time it reaches a multiple of 32 entries, in a way that throws <see cref="ObjectDisposedException" /> in a handshake
/// running beside one that releases a credential. A new certificate per run filled the cache; one per host name keeps
/// it below the first shrink (BL-7114).
/// </remarks>
public static class ReferenceCertificate
{
    private static readonly ConcurrentDictionary<string, Lazy<X509Certificate2>> CertificatesByHostName = new(StringComparer.Ordinal);

    /// <summary>Gives a copy of the self-signed RSA 2048 certificate for <paramref name="hostName" />, valid for a day from the process's first request for that name.</summary>
    /// <param name="hostName">The host name in its subject and subject alternative name.</param>
    /// <returns>The certificate with its private key, exported and loaded again so every platform's TLS server can use the key; the caller disposes it.</returns>
    public static X509Certificate2 CreateSelfSigned(string hostName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        X509Certificate2 created = CertificatesByHostName.GetOrAdd(hostName, static name => new Lazy<X509Certificate2>(() => Sign(name))).Value;
        lock (created)
        {
            return TlsServerCertificateKeys.Load(created);
        }
    }

    private static X509Certificate2 Sign(string hostName)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new($"CN={hostName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        SubjectAlternativeNameBuilder alternativeNames = new();
        alternativeNames.AddDnsName(hostName);
        request.CertificateExtensions.Add(alternativeNames.Build());
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(1));
    }
}

using System.Net;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// The name check curl's OpenSSL build runs where .NET's does not refuse: since curl 8.24.0
/// <c>ossl_verifyhost</c> (RFC 9525) never reads the certificate's common name. A host name
/// must match a DNS subjectAltName holding no NUL, an IP address an iPAddress subjectAltName,
/// so a certificate with no subjectAltName, or none of the target's kind, matches nothing
/// whatever its common name says. .NET falls back to the common name there (BL-415, BL-460,
/// BL-6745, ADR-1641 decision 3).
/// </summary>
internal static class OpenSslCommonNameRefusal
{
    /// <summary>
    /// Whether the OpenSSL build refuses <paramref name="certificate" /> for
    /// <paramref name="targetHost" /> although .NET may accept it by its common name: no
    /// subjectAltName of the target's kind (DNS name for a host name, IP address for an IP
    /// literal) could match.
    /// </summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <returns><see langword="true" /> when no name in the certificate may match the target.</returns>
    public static bool RefusesHostName(X509Certificate2 certificate, string targetHost)
    {
        var alternativeNames = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().ToArray();
        return IPAddress.TryParse(targetHost, out var address)
            ? !alternativeNames.Any(names => names.EnumerateIPAddresses().Contains(address))
            : !alternativeNames.Any(names => names.EnumerateDnsNames().Any(name => !name.Contains('\0')));
    }
}

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>Tells whether a server's certificate names the server, which a trust anchor record needs (RFC 7671 section 5.2, ADR-1837).</summary>
internal static class ServerCertificateNames
{
    /// <summary>
    /// Compares the certificate's DNS names, or its common name when it has none, with <paramref name="serverName" /> as RFC
    /// 6125 says: a wildcard is the whole leftmost label and stands for exactly one. A certificate or name that does not
    /// read as one is a mismatch.
    /// </summary>
    /// <param name="serverCertificate">The server's certificate as DER.</param>
    /// <param name="serverName">The DNS name of the server connected to.</param>
    /// <returns><see langword="true" /> when the certificate names the server.</returns>
    public static bool Include(byte[] serverCertificate, string serverName)
    {
        try
        {
            using X509Certificate2 certificate = X509CertificateLoader.LoadCertificate(serverCertificate);
            return certificate.MatchesHostname(serverName);
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException)
        {
            return false;
        }
    }
}

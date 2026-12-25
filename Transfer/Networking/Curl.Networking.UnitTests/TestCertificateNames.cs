using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// The subjectAltName extension a test leaf certificate carries so that curl 8.24.0's OpenSSL build
/// matches its host name, which it no longer does by the common name (BL-6745).
/// </summary>
internal static class TestCertificateNames
{
    /// <summary>Builds a subjectAltName extension holding <paramref name="dnsName" /> alone.</summary>
    /// <param name="dnsName">The DNS name the certificate stands for.</param>
    /// <returns>The extension to add to a certificate request.</returns>
    internal static X509Extension ForDnsName(string dnsName)
    {
        SubjectAlternativeNameBuilder names = new();
        names.AddDnsName(dnsName);
        return names.Build();
    }
}

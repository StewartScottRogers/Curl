using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Whether the certificate an <c>ldaps</c> server sent names the host connected to, which the
/// WinLDAP build checks on its own connection even when <c>-k</c> turns curl's own checks off
/// (STD-472, measured with curl 8.23.0: <c>-k</c> against a host the certificate does not name ends
/// as the bind's <c>Server Down</c>, exit 38, while a host it names succeeds).
/// </summary>
internal static class LdapsCertificateHostName
{
    /// <summary>
    /// Whether the server's own certificate, the first of <paramref name="peerCertificates" />, names
    /// <paramref name="host" />: an IP address is named by an IP subjectAltName; a host name by a DNS
    /// subjectAltName, or by the common name when the certificate has no DNS subjectAltName. A
    /// connection that sent no certificate (none to judge) is accepted, and one whose certificate
    /// cannot be read names nothing.
    /// </summary>
    /// <param name="peerCertificates">The DER certificates the server sent, its own first.</param>
    /// <param name="host">The host the transfer connected to; IPv6 brackets and one trailing dot are ignored.</param>
    /// <returns><see langword="false" /> when the certificate does not name the host.</returns>
    internal static bool Names(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host)
    {
        if (peerCertificates.Count == 0)
        {
            return true;
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadCertificate(peerCertificates[0].Span);
        }
        catch (CryptographicException)
        {
            return false;
        }

        using (certificate)
        {
            string bareHost = host.Trim('[', ']').TrimEnd('.');
            return IPAddress.TryParse(bareHost, out IPAddress? address)
                ? IpAlternativeNames(certificate).Any(name => name.Equals(address))
                : NamesHostName(certificate, bareHost);
        }
    }

    private static IEnumerable<IPAddress> IpAlternativeNames(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().SelectMany(names => names.EnumerateIPAddresses());

    private static bool NamesHostName(X509Certificate2 certificate, string host)
    {
        List<string> dnsNames = [.. certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().SelectMany(names => names.EnumerateDnsNames())];
        return dnsNames.Count > 0
            ? dnsNames.Any(name => PatternMatches(name, host))
            : PatternMatches(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false), host);
    }

    // As curl's Curl_cert_hostcheck: case is ignored, and a pattern "*.x.y" stands for any one
    // non-empty left-most label of the host.
    private static bool PatternMatches(string pattern, string host)
    {
        if (!pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            return string.Equals(pattern, host, StringComparison.OrdinalIgnoreCase);
        }

        int hostLabelEnd = host.IndexOf('.', StringComparison.Ordinal);
        return pattern.IndexOf('.', 2) > 0
            && hostLabelEnd > 0
            && string.Equals(pattern[1..], host[hostLabelEnd..], StringComparison.OrdinalIgnoreCase);
    }
}

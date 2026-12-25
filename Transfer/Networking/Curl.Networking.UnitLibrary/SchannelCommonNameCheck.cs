using System.Net;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// The name check curl's Schannel build runs with <c>--cacert</c> where .NET's does not
/// match: a certificate whose subjectAltName holds no DNS name is matched by its common
/// name, because <c>CertGetNameString(CERT_NAME_DNS_TYPE)</c> falls back to it (BL-150,
/// measured; BL-415). Public so the port of upstream's unit1397 runs
/// <see cref="PatternMatchesHost" /> (BL-2911).
/// </summary>
public static class SchannelCommonNameCheck
{
    /// <summary>
    /// Whether the Schannel build accepts <paramref name="certificate" /> for
    /// <paramref name="targetHost" /> by its common name: the target is a host name, not an
    /// IP literal, the certificate has no DNS subjectAltName, and its common name matches
    /// as curl's <c>Curl_cert_hostcheck</c> matches it.
    /// </summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <returns><see langword="true" /> when the common name matches the target.</returns>
    public static bool CommonNameMatches(X509Certificate2 certificate, string targetHost)
    {
        if (IPAddress.TryParse(targetHost, out _) || HasDnsAlternativeName(certificate))
        {
            return false;
        }

        var commonName = certificate.GetNameInfo(X509NameType.DnsName, forIssuer: false);
        return PatternMatchesHost(commonName, targetHost);
    }

    /// <summary>
    /// Whether a DNS subjectAltName of <paramref name="certificate" /> matches the host name
    /// <paramref name="targetHost" /> as curl's Schannel build matches it, which .NET's own
    /// check does not when the host has a trailing dot (BL-5808).
    /// </summary>
    /// <param name="certificate">The server certificate.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <returns><see langword="true" /> when a dNSName matches the host.</returns>
    public static bool DnsAlternativeNameMatches(X509Certificate2 certificate, string targetHost) =>
        !IPAddress.TryParse(targetHost, out _)
        && certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .Any(names => names.EnumerateDnsNames().Any(name => PatternMatchesHost(name, targetHost)));

    /// <summary>
    /// curl's <c>Curl_cert_hostcheck</c>: one trailing dot of the host is ignored, one of the
    /// certificate's name is not (curl 8.24.0), and case is ignored; a pattern starting <c>*.</c> with at least one more dot stands for any
    /// one non-empty left-most label of a host name that is not an IP literal.
    /// </summary>
    /// <param name="pattern">The name in the certificate.</param>
    /// <param name="host">The host connected to.</param>
    /// <returns><see langword="true" /> when the pattern matches the host.</returns>
    public static bool PatternMatchesHost(string pattern, string host)
    {
        if (pattern.Length == 0 || host.Length == 0)
        {
            return false;
        }

        host = WithoutTrailingDot(host);
        if (!pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            return string.Equals(pattern, host, StringComparison.OrdinalIgnoreCase);
        }

        return WildcardMatchesHost(pattern, host);
    }

    // curl requires two dots in a wildcard pattern, so "*.com" matches nothing, makes the
    // wildcard stand for at least one character, so ".hello.com" is no match for
    // "*.hello.com" (unit1397), and never lets one match an IP literal.
    private static bool WildcardMatchesHost(string pattern, string host)
    {
        var patternLabelEnd = pattern.IndexOf('.', StringComparison.Ordinal);
        var hostLabelEnd = host.IndexOf('.', StringComparison.Ordinal);
        if (pattern.LastIndexOf('.') == patternLabelEnd || hostLabelEnd < 1 || IPAddress.TryParse(host, out _))
        {
            return false;
        }

        return string.Equals(pattern[patternLabelEnd..], host[hostLabelEnd..], StringComparison.OrdinalIgnoreCase);
    }

    private static string WithoutTrailingDot(string name) => name.EndsWith('.') ? name[..^1] : name;

    private static bool HasDnsAlternativeName(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().Any(names => names.EnumerateDnsNames().Any());
}

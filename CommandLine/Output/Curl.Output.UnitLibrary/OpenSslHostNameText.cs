using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Output;

/// <summary>
/// curl 8.24.0's OpenSSL-build <c>-v</c> line for checking the host name against the server's
/// certificate: a port of <c>ossl_verifyhost</c> in <c>lib/vtls/openssl.c</c> and
/// <c>Curl_cert_hostcheck</c> in <c>lib/vtls/hostcheck.c</c> (ADR-0085).
/// </summary>
/// <remarks>
/// The subjectAltName entries of the host's kind (DNS names, or IP addresses for an IP
/// address) are tried in order. The subject's common name is never read (curl 8.24.0,
/// RFC 9525, ADR-1641): a certificate with no matching subjectAltName fails the check, and the
/// failed check writes the <c> subjectAltName does not match</c> info line. The error itself
/// is the transfer's to report.
/// </remarks>
internal static class OpenSslHostNameText
{
    private const string SubjectAlternativeNameOid = "2.5.29.17";

    /// <summary>Checks the host name against the certificate.</summary>
    /// <param name="certificate">The server's certificate.</param>
    /// <param name="hostName">The host name as the user gave it, an IP address without brackets.</param>
    /// <param name="line">The info line curl writes, without the <c>* </c> prefix.</param>
    /// <returns>Whether the host name matched, so that curl goes on to the verify result.</returns>
    internal static bool Matches(X509Certificate2 certificate, string hostName, out string? line)
    {
        var dnsNames = new List<string>();
        var ipAddresses = new List<IPAddress>();
        if (certificate.Extensions[SubjectAlternativeNameOid] is { } extension)
        {
            X509SubjectAlternativeNameExtension alternativeNames = new(extension.RawData);
            dnsNames.AddRange(alternativeNames.EnumerateDnsNames());
            ipAddresses.AddRange(alternativeNames.EnumerateIPAddresses());
        }

        line = AlternativeNameLine(dnsNames, ipAddresses, hostName, out var matched);
        return matched;
    }

    private static string AlternativeNameLine(List<string> dnsNames, List<IPAddress> ipAddresses, string hostName, out bool matched)
    {
        var address = IpAddress(hostName);
        matched = true;
        if (address is null && dnsNames.FirstOrDefault(name => !name.Contains('\0') && HostMatches(name, hostName)) is { } matchedName)
        {
            return $"  subjectAltName: \"{hostName}\" matches cert's \"{matchedName}\"";
        }

        if (address is not null && ipAddresses.Contains(address))
        {
            return $"  subjectAltName: \"{hostName}\" matches cert's IP address!";
        }

        matched = false;
        return $" subjectAltName does not match {HostKind(address)} {hostName}";
    }
    // curl's peer type: an IPv4 address only in the dotted-quad form inet_pton accepts.
    private static IPAddress? IpAddress(string hostName)
    {
        return IPAddress.TryParse(hostName, out var address) &&
            (address.AddressFamily == AddressFamily.InterNetworkV6 || hostName.Count(character => character == '.') == 3)
            ? address
            : null;
    }

    private static string HostKind(IPAddress? address)
    {
        return address is null ? "hostname"
            : address.AddressFamily == AddressFamily.InterNetwork ? "IPv4 address"
            : "IPv6 address";
    }

    // Curl_cert_hostcheck and hostmatch: RFC 6125 6.4.3, a wildcard only as the whole
    // leftmost label of a pattern with at least two dots, never for an IP address (the caller sends only host names here). A trailing
    // dot on the host name is ignored; one on the certificate's name is not (curl 8.24.0).
    private static bool HostMatches(string pattern, string hostName)
    {
        if (pattern.Length == 0 || hostName.Length == 0)
        {
            return false;
        }

        hostName = TrimTrailingDot(hostName);
        return pattern.StartsWith("*.", StringComparison.Ordinal)
            ? WildcardMatches(pattern, hostName)
            : LabelsMatch(hostName, pattern);
    }

    private static bool WildcardMatches(string pattern, string hostName)
    {
        if (hostName.StartsWith('.'))
        {
            return false;
        }

        var patternLabelEnd = pattern.IndexOf('.', StringComparison.Ordinal);
        if (pattern.LastIndexOf('.') == patternLabelEnd)
        {
            return LabelsMatch(hostName, pattern);
        }

        var hostLabelEnd = hostName.IndexOf('.', StringComparison.Ordinal);
        return hostLabelEnd >= 0 && LabelsMatch(hostName[hostLabelEnd..], pattern[patternLabelEnd..]);
    }

    private static string TrimTrailingDot(string name)
    {
        return name.EndsWith('.') ? name[..^1] : name;
    }

    private static bool LabelsMatch(string hostName, string pattern)
    {
        return string.Equals(hostName, pattern, StringComparison.OrdinalIgnoreCase);
    }
}

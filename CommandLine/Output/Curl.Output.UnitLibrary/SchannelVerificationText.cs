using System.Net;
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// curl 8.23.0's Schannel-build <c>-v</c> lines for the certificate check at the end of a
/// handshake: a port of the <c>infof</c> calls of <c>schannel_connect_step3</c> and
/// <c>add_certs_to_store</c> in <c>lib/vtls/schannel.c</c>, measured on Windows (BL-3754, CGR-225).
/// </summary>
internal static class SchannelVerificationText
{
    /// <summary>Returns the lines for a completed handshake.</summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns>
    /// The <c>added N certificate(s) from CA file</c> line when a <c>--cacert</c> file added any,
    /// then the <c>connection hostname ... validated</c> line when the host name was checked. A
    /// failed handshake gets only the first, for curl loads the file before it judges the chain
    /// and prints the host line only after the chain passed (STD-284, BL-6441); a name-only refusal adds
    /// one <c>did not match</c> line per certificate name (STD-409, BL-6639).
    /// </returns>
    internal static IReadOnlyList<string> Lines(TlsHandshakeEvent handshake)
    {
        if (handshake.Failed)
        {
            return [.. CaCertificateLines(handshake), .. DidNotMatchLines(handshake)];
        }

        return [.. CaCertificateLines(handshake), .. HostNameLines(handshake)];
    }

    // Under -k the Schannel build never loads the --cacert file, so it prints neither line (STD-445, STD-446,
    // measured with System32 curl 8.23.0); a file that adds nothing is named by a "did not add" line (STD-445).
    private static IReadOnlyList<string> CaCertificateLines(TlsHandshakeEvent handshake)
    {
        if (handshake.CaCertificateFile is not { } file || !VerifiesPeer(handshake))
        {
            return [];
        }

        return handshake.CaCertificateCount > 0
            ? [$"schannel: added {handshake.CaCertificateCount} certificate(s) from CA file '{file}'"]
            : [$"schannel: did not add any certificates from CA file '{file}'"];
    }

    /// <summary>
    /// Returns whether the handshake verified the peer: <c>-k</c> is the only thing that leaves
    /// <see cref="TlsHandshakeEvent.VerifiedHostName" /> unset.
    /// </summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns><see langword="true" /> when the peer was verified.</returns>
    internal static bool VerifiesPeer(TlsHandshakeEvent handshake) => handshake.VerifiedHostName is not null;

    /// <summary>
    /// Returns the host-name lines of a handshake that passed: a <c>did not match</c> line for each
    /// certificate name ahead of the one that matched, then <c>validated</c> naming the matched
    /// one, or for an IP address <c>matched cert's IP address!</c> (STD-409, BL-6639; measured,
    /// System32 curl 8.23.0).
    /// </summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns>The lines, empty when the host name was not checked.</returns>
    internal static IReadOnlyList<string> HostNameLines(TlsHandshakeEvent handshake)
    {
        if (handshake.VerifiedHostName is not { } host)
        {
            return [];
        }

        if (IPAddress.TryParse(host, out _))
        {
            return [$"schannel: connection hostname ({host}) matched cert's IP address!"];
        }

        var names = CertificateNamesOf(handshake.ServerCertificate);
        var matched = names.FindIndex(name => PatternMatchesHost(name, host));
        return
        [
            .. names.Take(Math.Max(matched, 0)).Select(name => DidNotMatchLine(host, name)),
            $"schannel: connection hostname ({host}) validated against certificate name ({(names.Count == 0 ? host : names[Math.Max(matched, 0)])})",
        ];
    }

    private static IReadOnlyList<string> DidNotMatchLines(TlsHandshakeEvent handshake)
    {
        if (!handshake.HostNameMismatched || handshake.CaCertificateFile is null || handshake.VerifiedHostName is not { } host || IPAddress.TryParse(host, out _))
        {
            return [];
        }

        return [.. CertificateNamesOf(handshake.ServerCertificate).Select(name => DidNotMatchLine(host, name))];
    }

    private static string DidNotMatchLine(string host, string name) =>
        $"schannel: connection hostname ({host}) did not match against certificate name ({name})";

    // The names CertGetNameString(CERT_NAME_DNS_TYPE) lists: the DNS subjectAltName entries in
    // order, or the common name when there are none.
    private static List<string> CertificateNamesOf(X509Certificate2? certificate)
    {
        if (certificate is null)
        {
            return [];
        }

        var dnsNames = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .SelectMany(names => names.EnumerateDnsNames()).ToList();
        if (dnsNames.Count > 0)
        {
            return dnsNames;
        }

        return certificate.GetNameInfo(X509NameType.DnsName, false) is { Length: > 0 } commonName ? [commonName] : [];
    }

    // curl's Curl_cert_hostcheck: one trailing dot is ignored, case is ignored, and "*." with
    // another dot after it stands for exactly one non-empty left-most label.
    private static bool PatternMatchesHost(string pattern, string host)
    {
        pattern = pattern.TrimEnd('.');
        host = host.TrimEnd('.');
        if (!pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            return string.Equals(pattern, host, StringComparison.OrdinalIgnoreCase);
        }

        var patternLabelEnd = pattern.IndexOf('.', StringComparison.Ordinal);
        var hostLabelEnd = host.IndexOf('.', StringComparison.Ordinal);
        return pattern.LastIndexOf('.') != patternLabelEnd
            && hostLabelEnd >= 1
            && string.Equals(pattern[patternLabelEnd..], host[hostLabelEnd..], StringComparison.OrdinalIgnoreCase);
    }
}

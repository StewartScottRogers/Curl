namespace Curl.Networking;

/// <summary>
/// Why a lookup found nothing. A <see cref="DnsServerResolver" />'s values are one per c-ares status it can
/// end with (<c>ares_status_t</c>), and <see cref="DnsLookupFailureText.Describe" /> gives the text curl's
/// c-ares build prints in brackets after <c>Could not resolve host: &lt;host&gt;</c>; the <c>Doh</c> values are
/// <see cref="DohDnsResolver" />'s.
/// </summary>
public enum DnsLookupFailure
{
    /// <summary>The lookup found what it asked for.</summary>
    None,

    /// <summary>The server answered NOERROR with no record of the type asked for (<c>ARES_ENODATA</c>).</summary>
    NoData,

    /// <summary>The server answered FORMERR (<c>ARES_EFORMERR</c>).</summary>
    FormatError,

    /// <summary>The server answered SERVFAIL (<c>ARES_ESERVFAIL</c>), or a code c-ares treats as it.</summary>
    ServerFailure,

    /// <summary>The server answered NXDOMAIN (<c>ARES_ENOTFOUND</c>).</summary>
    NotFound,

    /// <summary>The server answered NOTIMP (<c>ARES_ENOTIMP</c>).</summary>
    NotImplemented,

    /// <summary>The server answered REFUSED (<c>ARES_EREFUSED</c>).</summary>
    Refused,

    /// <summary>The name cannot be put in a query (<c>ARES_EBADNAME</c>).</summary>
    BadName,

    /// <summary>The server's answer did not decode (<c>ARES_EBADRESP</c>).</summary>
    BadReply,

    /// <summary>No server could be reached: a socket could not be opened, bound or connected, or the server refused it (<c>ARES_ECONNREFUSED</c>).</summary>
    Unreachable,

    /// <summary>Every attempt timed out (<c>ARES_ETIMEOUT</c>).</summary>
    Timeout,

    /// <summary>
    /// The <c>--dns-servers</c> list, <c>--dns-ipv4-addr</c> or <c>--dns-ipv6-addr</c> did not parse
    /// (<c>ARES_EBADSTR</c>), which curl reports as exit 43, not exit 6.
    /// </summary>
    BadConfiguration,

    /// <summary>
    /// The handle's <c>CURLOPT_RESOLVER_START_FUNCTION</c> refused the lookup, which curl 8.22.0's <c>Curl_resolv</c>
    /// reports as exit 42 (<c>CURLE_ABORTED_BY_CALLBACK</c>) under the plain <c>Could not resolve host</c> message.
    /// </summary>
    AbortedByCallback,

    /// <summary>
    /// The DoH resolver could not put the name in a query because a label is empty or over 63 bytes
    /// (<c>DOH_DNS_BAD_LABEL</c>), which curl 8.22.0 reports as exit 27 <c>Failed to encode DoH packet [1]</c>
    /// and sends nothing (CGR-158).
    /// </summary>
    DohBadLabel,

    /// <summary>
    /// The DoH resolver could not put the name in a query because the query would be over 272 bytes
    /// (<c>DOH_DNS_NAME_TOO_LONG</c>), which curl 8.22.0 reports as exit 27 <c>Failed to encode DoH packet [13]</c>
    /// and sends nothing (CGR-158).
    /// </summary>
    DohNameTooLong,

    /// <summary>
    /// The DoH server answered every address query the DoH resolver sent with NXDOMAIN or with no address. The
    /// transfer fails with the plain <c>Could not resolve host</c> message, and <see cref="TcpConnector" /> keeps
    /// the failure as a negative DNS cache entry at once (ADR-1512, BL-6160).
    /// </summary>
    DohNoAddress,

    /// <summary>
    /// The Oblivious DoH resolver could not connect to the proxy that relays its queries (<c>--odoh-proxy</c>), so the
    /// transfer says <c>Could not resolve host: &lt;host&gt; (Oblivious DoH proxy unreachable)</c> (BL-6389).
    /// </summary>
    ObliviousDohProxyUnreachable,

    /// <summary>The Oblivious DoH resolver did not trust the proxy's certificate (BL-6389).</summary>
    ObliviousDohProxyCertificateNotTrusted,

    /// <summary>The Oblivious DoH resolver could not connect to the target it fetches its configs from (<c>--odoh-target</c>) (BL-6389).</summary>
    ObliviousDohTargetUnreachable,

    /// <summary>The Oblivious DoH resolver did not trust the target's certificate (BL-6389).</summary>
    ObliviousDohTargetCertificateNotTrusted,

    /// <summary>The DNS-over-QUIC resolver did not trust the server's certificate (<c>--dns-over-quic</c>, BL-7165).</summary>
    DnsOverQuicCertificateNotTrusted,
}

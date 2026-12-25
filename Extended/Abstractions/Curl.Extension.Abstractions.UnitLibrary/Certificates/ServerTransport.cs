namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// The transport protocol a checked server's service is named by, as DANE needs for its TLSA name (RFC 6698 section 3).
/// </summary>
public enum ServerTransport
{
    /// <summary>A TCP service, or one the TCP service's records name too: HTTPS over HTTP/3 and WebTransport (ADR-1682).</summary>
    Tcp,

    /// <summary>A service that runs over UDP alone: DNS over QUIC and CoAP over DTLS (ADR-1695).</summary>
    Udp,
}

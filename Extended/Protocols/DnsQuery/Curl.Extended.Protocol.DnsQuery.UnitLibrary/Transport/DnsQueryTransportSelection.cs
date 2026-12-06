using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport.Https;
using Curl.Extended.Protocol.DnsQuery.Transport.Quic;
using Curl.Extended.Protocol.DnsQuery.Transport.Tcp;
using Curl.Extended.Protocol.DnsQuery.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.Transport.Udp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.Transport;

/// <summary>
/// The transports <c>--dns-transport</c> names (ADR-1140), and the transport each name gives. Each transport adds its
/// name to <see cref="Names" /> and its case to <see cref="TransportOf" />, and nothing else here.
/// </summary>
internal static class DnsQueryTransportSelection
{
    /// <summary>UDP (RFC 1035 section 4.2.1), retried over TCP when the answer is truncated; the default.</summary>
    public const string Udp = "udp";

    /// <summary>TCP with a two-octet length prefix (RFC 1035 section 4.2.2).</summary>
    public const string Tcp = "tcp";

    /// <summary>DNS over TLS (RFC 7858), port 853 by default.</summary>
    public const string Tls = "tls";

    /// <summary>DNS over QUIC (RFC 9250), port 853 by default.</summary>
    public const string Quic = "quic";

    /// <summary>DNS over HTTPS (RFC 8484), a POST to /dns-query on port 443 by default.</summary>
    public const string Https = "https";

    /// <summary>Gets every transport's name, in the order <c>--dns-transport</c>'s help lists them.</summary>
    public static IReadOnlyList<string> Names { get; } = [Udp, Tcp, Tls, Quic, Https];

    /// <summary>Gives the transport a name names, over curl's connection services.</summary>
    /// <param name="name">The name, in either case.</param>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The transport.</returns>
    /// <exception cref="DnsQueryException">No transport has that name (exit 2).</exception>
    public static IDnsQueryTransport TransportOf(string name, ProtocolHandlerServices services) =>
        name.ToLowerInvariant() switch
        {
            Udp => new DnsUdpTransport(services.DatagramConnector, new DnsTcpTransport(services.Connector)),
            Tcp => new DnsTcpTransport(services.Connector),
            Tls => new DnsTlsTransport(services.Connector, services.TlsProvider),
            Quic => new DnsQuicTransport(services.DatagramConnector, services.TlsProvider),
            Https => new DnsHttpsTransport(services.Connector, services.TlsProvider),
            _ => throw new DnsQueryException(CurlExitCode.FailedInit, $"--dns-transport {name} names no transport; give one of {string.Join(", ", Names)}"),
        };

    /// <summary>
    /// Gives the transport a name names for a transfer, so that a query never bypasses the transfer's proxy (EXT-153,
    /// ADR-1546): the TCP-based transports tunnel through the proxy; UDP and QUIC datagrams go in a CONNECT-UDP tunnel
    /// through an HTTP or HTTPS proxy (RFC 9298, BL-6468, <see cref="ProxyDatagramRoute" />), through a SOCKS5 or SOCKS5h
    /// proxy's UDP relay (RFC 1928 section 7, BL-6469), or through a datagram
    /// connector that itself reaches every target through a proxy (<c>--masque</c>); through a SOCKS4 proxy UDP queries go
    /// over TCP through it (RFC 7766 section 5), and DNS over QUIC, which has no TCP form, is refused.
    /// </summary>
    /// <param name="name">The name, in either case.</param>
    /// <param name="services">Curl's connection services.</param>
    /// <param name="context">The transfer, whose proxy decides the route.</param>
    /// <returns>The transport.</returns>
    /// <exception cref="DnsQueryException">
    /// No transport has that name (exit 2), or <c>--dns-transport quic</c> was asked for through a SOCKS4 proxy (exit 97).
    /// </exception>
    public static IDnsQueryTransport TransportFor(string name, ProtocolHandlerServices services, ITransferContext context)
    {
        IDatagramConnector routed = ProxyDatagramRoute.ConnectorFor(context, services.DatagramConnector, services.Connector);
        IDnsQueryTransport transport = TransportOf(name, services with { DatagramConnector = routed });
        if (context.Proxy is not { } proxy || routed is IProxyDatagramConnector)
        {
            return transport;
        }

        return transport switch
        {
            DnsUdpTransport => QueriesOverTcpThroughProxy(services, context, proxy),
            DnsQuicTransport => throw new DnsQueryException(CurlExitCode.Proxy, $"dns:// over QUIC cannot go through the proxy {proxy.Host}:{proxy.Port}: QUIC runs over UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, another --dns-transport, or --noproxy to connect directly"),
            _ => transport,
        };
    }

    /// <summary>Gives the TCP transport for a UDP query through <paramref name="proxy" />, saying so under <c>-v</c>.</summary>
    private static DnsTcpTransport QueriesOverTcpThroughProxy(ProtocolHandlerServices services, ITransferContext context, ProxyEndpoint proxy)
    {
        context.Events.ReportInfo($"dns:// over UDP cannot go through the proxy {proxy.Host}:{proxy.Port}; querying over TCP through it");
        return new DnsTcpTransport(services.Connector);
    }
}

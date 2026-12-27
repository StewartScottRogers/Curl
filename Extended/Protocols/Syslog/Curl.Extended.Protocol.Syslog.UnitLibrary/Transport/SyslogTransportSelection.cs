using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Transport.Tcp;
using Curl.Extended.Protocol.Syslog.Transport.Tls;
using Curl.Extended.Protocol.Syslog.Transport.Udp;
using Curl.Extended.Protocol.Syslog.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport;

/// <summary>
/// The transports <c>--syslog-transport</c> names, and the one a transfer's messages go over. A transfer's proxy is
/// never bypassed: TCP tunnels through it, UDP goes in a CONNECT-UDP tunnel or a SOCKS5 relay, and UDP through a
/// SOCKS4 proxy, which carries none, is refused (ADR-1972). A <c>syslogs:</c> URL
/// goes over TLS whatever the option names.
/// </summary>
internal static class SyslogTransportSelection
{
    /// <summary>One datagram for each message (RFC 5426); the default.</summary>
    public const string Udp = "udp";

    /// <summary>One connection with octet counting (RFC 6587).</summary>
    public const string Tcp = "tcp";

    /// <summary>Gets every transport's name.</summary>
    public static IReadOnlyList<string> Names { get; } = [Udp, Tcp];

    /// <summary>Gives a transfer's transport: TLS for <c>syslogs:</c>, else the one the name names.</summary>
    /// <param name="name">The name, in either case.</param>
    /// <param name="services">Curl's connection services.</param>
    /// <param name="context">The transfer, whose proxy decides the route.</param>
    /// <returns>The transport.</returns>
    /// <exception cref="SyslogException">No transport has that name (exit 2), or UDP cannot go through the proxy (exit 97).</exception>
    public static ISyslogTransport TransportFor(string name, ProtocolHandlerServices services, ITransferContext context) =>
        NameOf(name) switch
        {
            _ when context.Url.Scheme == SyslogUrl.SecureScheme => new SyslogTlsTransport(services.Connector, services.TlsProvider),
            Tcp => new SyslogTcpTransport(services.Connector),
            _ => UdpOverRouteOf(services, context),
        };

    private static string NameOf(string name)
    {
        string known = name.ToLowerInvariant();
        return Names.Contains(known)
            ? known
            : throw new SyslogException(CurlExitCode.FailedInit, $"--syslog-transport {name} names no transport; give one of {string.Join(", ", Names)}");
    }

    private static SyslogUdpTransport UdpOverRouteOf(ProtocolHandlerServices services, ITransferContext context)
    {
        IDatagramConnector routed = ProxyDatagramRoute.ConnectorFor(context, services.DatagramConnector, services.Connector);
        return context.Proxy is { } proxy && routed is not IProxyDatagramConnector
            ? throw new SyslogException(CurlExitCode.Proxy, $"syslog:// over UDP cannot go through the proxy {proxy.Host}:{proxy.Port}; give --syslog-transport tcp, or --noproxy to connect directly")
            : new SyslogUdpTransport(routed);
    }
}

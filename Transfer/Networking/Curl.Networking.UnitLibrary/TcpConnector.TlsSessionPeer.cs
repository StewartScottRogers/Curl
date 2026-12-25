using System.Globalization;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    private const string HttpsProxyScheme = "https-proxy";

    /// <summary>
    /// Names the server a connection for <paramref name="target" /> was opened for and its route there, so a TLS session
    /// received over it is offered only to the same server by the same route (ADR-1877).
    /// </summary>
    /// <param name="target">The connection's target.</param>
    /// <param name="dialed">The socket the connection was dialled over.</param>
    /// <returns>The peer.</returns>
    private TlsSessionPeer TlsSessionPeerOf(ConnectTarget target, DialedSocket dialed) =>
        new(
            target.IsForwardProxy ? HttpsProxyScheme : SchemeOf(target),
            target.Host,
            target.Port,
            RouteOf(dialed, PreProxy, target.Proxy),
            DialledInsteadOf(target));

    // The --connect-to mapping comes before the alt-svc alternative, as DestinationOf has it.
    private string? DialledInsteadOf(ConnectTarget target)
    {
        ConnectDestination mapped = _connectToMappings.Map(target.Host, target.Port, target.TlsDisplayHost);
        return mapped.IsMapped ? HostAndPort(mapped.Host, mapped.Port)
            : target.AltSvcRoute is { } route ? HostAndPort(route.Alternative.Host, route.Alternative.Port)
            : null;
    }

    // The HTTPS proxy a tunnel goes through, for the handshake with the proxy itself.
    private TlsSessionPeer TlsSessionPeerOfProxy(ProxyEndpoint proxy, DialedSocket dialed) =>
        new(HttpsProxyScheme, proxy.Host, proxy.Port, RouteOf(dialed, PreProxy, proxy: null));

    // The scheme the connection is pooled by; a target that is never pooled may name none.
    private static string SchemeOf(ConnectTarget target) => target.PoolScheme?.ToLowerInvariant() ?? "tls";

    private static string? RouteOf(DialedSocket dialed, ProxyEndpoint? preProxy, ProxyEndpoint? proxy)
    {
        string route = string.Join(' ', new[] { dialed.UnixSocketPath, HopTo(preProxy), HopTo(proxy) }.Where(hop => hop is not null));
        return route.Length == 0 ? null : route;
    }

    private static string? HopTo(ProxyEndpoint? proxy) =>
        proxy is null ? null
            : proxy.UnixSocketPath is null ? $"{proxy.Kind} {HostAndPort(proxy.Host, proxy.Port)}"
            : $"{proxy.Kind} {proxy.UnixSocketPath}";

    private static string HostAndPort(string host, int port) => string.Create(CultureInfo.InvariantCulture, $"{host.ToLowerInvariant()}:{port}");
}

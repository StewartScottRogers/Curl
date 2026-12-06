namespace Curl.Protocol.Abstractions;

/// <summary>
/// Picks the datagram connector a UDP-based protocol's transfer opens its channel through, so its datagrams never
/// bypass the proxy the transfer selected (EXT-153, BL-6468, ADR-1546).
/// </summary>
public static class ProxyDatagramRoute
{
    /// <summary>
    /// Gives the datagram connector for <paramref name="context" />: a CONNECT-UDP tunnel through the transfer's
    /// HTTP or HTTPS proxy (<see cref="HttpProxyUdpTunnelConnector" />) when one is selected, a
    /// <paramref name="tunnelConnector" /> is given and <paramref name="datagramConnector" /> does not already reach
    /// every target through a proxy (<see cref="IProxyDatagramConnector" />, <c>--masque</c>); otherwise
    /// <paramref name="datagramConnector" /> itself.
    /// </summary>
    /// <remarks>
    /// With a SOCKS proxy, or with no <paramref name="tunnelConnector" />, the connector given back is
    /// <paramref name="datagramConnector" />, which is no <see cref="IProxyDatagramConnector" /> unless it already was,
    /// so a caller that refuses a proxied transfer over a direct connector still refuses it.
    /// </remarks>
    /// <param name="context">The transfer, whose proxy decides the route.</param>
    /// <param name="datagramConnector">curl's datagram connector, or the one an extension put in its place.</param>
    /// <param name="tunnelConnector">curl's connector, which opens CONNECT-UDP tunnels; <see langword="null" /> for none.</param>
    /// <returns>The connector to open the transfer's channel through.</returns>
    public static IDatagramConnector ConnectorFor(ITransferContext context, IDatagramConnector datagramConnector, IConnector? tunnelConnector)
    {
        ArgumentNullException.ThrowIfNull(context);
        return datagramConnector is not IProxyDatagramConnector
            && tunnelConnector is not null
            && context.Proxy is { Kind: ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https } proxy
                ? new HttpProxyUdpTunnelConnector(tunnelConnector, proxy, context.Events)
                : datagramConnector;
    }
}

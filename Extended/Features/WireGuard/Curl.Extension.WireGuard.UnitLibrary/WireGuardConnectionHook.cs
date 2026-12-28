using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.Tunnel;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard;

/// <summary>The <c>--wireguard</c> connection hook: curl's connector is set aside for one that tunnels each connection through WireGuard.</summary>
/// <param name="configuration">The wg-quick configuration <c>--wireguard</c> named.</param>
/// <param name="tunnels">The open tunnels, which every connection to the same peer shares (ADR-1862).</param>
/// <param name="routing">What <c>--connect-to</c> and <c>--resolve</c> ask for (ADR-2027).</param>
internal sealed class WireGuardConnectionHook(WireGuardConfiguration configuration, WireGuardSharedTunnels tunnels, TunnelRouting? routing = null) : IConnectionHook
{
    /// <inheritdoc />
    public ExtensionOption Option => WireGuardExtension.Option;

    /// <summary>Gets the configuration the tunnel is set up from.</summary>
    public WireGuardConfiguration Configuration => configuration;

    /// <inheritdoc />
    public IConnector ConnectorOver(IConnector curlConnector) => new WireGuardConnector(configuration, tunnels, routing: routing);

    /// <summary>Gives the connector that tunnels each connection and runs curl's TLS handshake through it for a TLS target (ADR-1055), offering what <paramref name="curlConnector" /> offers through ALPN.</summary>
    /// <param name="curlConnector">The connector curl would use; set aside but for its ALPN list.</param>
    /// <param name="curlTlsProvider">The TLS provider curl built from the option group's TLS options.</param>
    /// <returns>The tunnel's connector.</returns>
    public IConnector ConnectorOver(IConnector curlConnector, ITlsProvider curlTlsProvider)
    {
        ArgumentNullException.ThrowIfNull(curlConnector);
        return new WireGuardConnector(configuration, tunnels, curlTlsProvider, curlConnector.HttpOverTlsApplicationProtocols, curlConnector, routing);
    }

    /// <summary>Gives a datagram connector that opens each UDP socket inside the tunnel, so nothing leaves outside it (ADR-1163).</summary>
    /// <param name="curlDatagramConnector">The datagram connector curl would use; set aside.</param>
    /// <returns>The tunnel's datagram connector.</returns>
    public IDatagramConnector DatagramConnectorOver(IDatagramConnector curlDatagramConnector) =>
        new WireGuardDatagramConnector(configuration, tunnels, new WireGuardConnector(configuration, tunnels));
}

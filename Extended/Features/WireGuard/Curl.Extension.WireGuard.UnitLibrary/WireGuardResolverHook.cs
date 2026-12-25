using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Resolution;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.Tunnel;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard;

/// <summary>The <c>--wireguard</c> resolver hook: curl's resolver is set aside for the tunnel's DNS (ADR-1161), so an HTTP/3 name is never looked up outside it (BL-4392).</summary>
/// <param name="configuration">The wg-quick configuration <c>--wireguard</c> named.</param>
/// <param name="tunnels">The open tunnels, which the connection hook shares.</param>
internal sealed class WireGuardResolverHook(WireGuardConfiguration configuration, WireGuardSharedTunnels tunnels) : IResolverHook
{
    /// <inheritdoc />
    public ExtensionOption Option => WireGuardExtension.Option;

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver) =>
        new WireGuardTunnelDnsResolver(new WireGuardConnector(configuration, tunnels));
}

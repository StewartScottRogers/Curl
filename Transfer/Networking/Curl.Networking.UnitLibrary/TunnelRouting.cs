using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What a connector that opens every connection through a tunnel (<c>--ssh-jump</c>, <c>--wireguard</c>) makes of the
/// options that choose where a connection goes (ADR-2027): the address it asks the tunnel for under <c>--connect-to</c>
/// and <c>--resolve</c>, and the proxies curl cannot reach through a tunnel.
/// </summary>
/// <param name="resolveEntries">The transfer's <c>--resolve</c> values.</param>
/// <param name="connectToMappings">The transfer's <c>--connect-to</c> values.</param>
public sealed class TunnelRouting(IReadOnlyList<string> resolveEntries, IReadOnlyList<string> connectToMappings)
{
    private readonly ResolveOverrides _resolveOverrides = ResolveOverrides.Parse(resolveEntries);
    private readonly ConnectToMappings _connectToMappings = new(connectToMappings);

    /// <summary>Gets the routing of a transfer with neither option.</summary>
    public static TunnelRouting None { get; } = new([], []);

    /// <summary>
    /// Gives why the tunnel cannot reach <paramref name="target" /> through its proxy, in a message naming
    /// <paramref name="option" /> and the proxy: a proxy on a Unix domain socket, which is on this computer, or SOCKS4 or
    /// SOCKS5 asked for a host name, which is looked up on this computer and so outside the tunnel.
    /// </summary>
    /// <param name="option">The tunnel's option.</param>
    /// <param name="target">The target, whose <see cref="ConnectTarget.Proxy" /> is set.</param>
    /// <param name="proxy">The target's proxy.</param>
    /// <returns>The message, or <see langword="null" /> when the proxy is reached through the tunnel.</returns>
    public static string? ProxyRefusal(string option, ConnectTarget target, ProxyEndpoint proxy)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(proxy);
        var unreached = $"so {target.Host} port {target.Port} is not connected to";
        if (proxy.UnixSocketPath is { } path)
        {
            return $"{option} cannot reach the proxy on the Unix domain socket {path}, {unreached}";
        }

        return proxy.Kind is ProxyKind.Socks4 or ProxyKind.Socks5 && !IPAddress.TryParse(target.Host.Trim('[', ']'), out _)
            ? $"{option} cannot go through the proxy {proxy.Host}:{proxy.Port}: it would look {target.Host} up outside the tunnel (use socks4a:// or socks5h://), {unreached}"
            : null;
    }

    /// <summary>
    /// Gives <paramref name="target" /> with the host and port to ask the tunnel for: what <c>--connect-to</c> maps an
    /// origin to, then the address a <c>--resolve</c> entry gives. TLS still names the target's own host. A forward proxy
    /// is never mapped by <c>--connect-to</c>, as curl maps only the origin.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>The target to open.</returns>
    public ConnectTarget Routed(ConnectTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (host, port) = ConnectedTo(target);
        var address = Resolved(host, port);
        return (address, port) == (target.Host, target.Port)
            ? target
            : target with { Host = address, Port = port, TlsServerName = target.TlsServerName ?? target.Host };
    }

    // curl applies --connect-to to the origin, never to a proxy it forwards through.
    private (string Host, int Port) ConnectedTo(ConnectTarget target)
    {
        var mapped = target.IsForwardProxy ? null : _connectToMappings.Map(target.Host, target.Port);
        return mapped is { IsMapped: true } ? (mapped.Host, mapped.Port) : (target.Host, target.Port);
    }

    /// <summary>Gives the address a <c>--resolve</c> entry gives for <paramref name="host" />, else the name itself, which the tunnel's far side looks up.</summary>
    /// <param name="host">The host.</param>
    /// <param name="port">The port.</param>
    /// <returns>The address or the name.</returns>
    public string Resolved(string host, int port) => _resolveOverrides.Find(host, port) is [var first, ..] ? first.ToString() : host;
}

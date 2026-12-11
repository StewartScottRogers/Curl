using System.Text;

namespace Curl.Extension.Abstractions.Connection;

/// <summary>
/// How an extension reaches an <c>http</c> or <c>https</c> endpoint of its own, such as an OAuth 2.0 token endpoint or
/// an OTLP collector, through the proxy the transfer selected (<c>-x</c>, the proxy variables), as curl's own requests
/// go (ADR-1621): directly when there is no proxy or the transfer's <see cref="ITransferContext.NoProxy" /> list
/// exempts the endpoint's host; an <c>http</c> endpoint through an HTTP or HTTPS proxy is sent to the proxy in absolute
/// form; any other is tunnelled to the endpoint through the proxy (CONNECT, or the SOCKS handshake).
/// </summary>
/// <param name="Target">Where the connection is opened: the endpoint, the proxy it is forwarded to, or the endpoint through a tunnel.</param>
/// <param name="RequestTarget">The request line's target: the endpoint's absolute URL when forwarded, else its path and query.</param>
/// <param name="ProxyAuthorization">
/// The <c>Proxy-Authorization</c> value a forwarded request carries (<c>Basic</c>, from the proxy's credential), or
/// <see langword="null" /> when the request is not forwarded or the proxy has no credential.
/// </param>
public sealed record ProxiedEndpointRoute(ConnectTarget Target, string RequestTarget, string? ProxyAuthorization)
{
    /// <summary>Gives the route to <paramref name="endpoint" />.</summary>
    /// <param name="endpoint">The endpoint, an absolute <c>http</c> or <c>https</c> URL.</param>
    /// <param name="proxy">The transfer's proxy (<see cref="ITransferContext.Proxy" />), or <see langword="null" /> for none.</param>
    /// <param name="noProxy">The transfer's no-proxy list (<see cref="ITransferContext.NoProxy" />), or <see langword="null" />.</param>
    /// <returns>
    /// The route. Its <see cref="Target" /> checks the endpoint's certificate whatever <c>-k</c> says
    /// (<see cref="ConnectTarget.IgnoresInsecure" />, ADR-1596, ADR-1601).
    /// </returns>
    public static ProxiedEndpointRoute For(Uri endpoint, ProxyEndpoint? proxy, string? noProxy)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var direct = new ConnectTarget(endpoint.IdnHost, endpoint.Port, endpoint.Scheme == Uri.UriSchemeHttps) { IgnoresInsecure = true };
        if (proxy is null || NoProxyList.Exempts(endpoint.IdnHost, noProxy))
        {
            return new(direct, endpoint.PathAndQuery, null);
        }

        return direct.UseTls || proxy.Kind is not (ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https)
            ? new(direct with { Proxy = proxy }, endpoint.PathAndQuery, null)
            : new(
                new ConnectTarget(proxy.Host, proxy.Port, proxy.Kind == ProxyKind.Https) { IsForwardProxy = true, ForwardProxy = proxy },
                endpoint.AbsoluteUri,
                BasicCredentialOf(proxy));
    }

    private static string? BasicCredentialOf(ProxyEndpoint proxy) =>
        proxy.Credential is { } credential
            ? "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credential.UserName}:{credential.Password}"))
            : null;
}

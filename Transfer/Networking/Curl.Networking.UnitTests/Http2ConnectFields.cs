using System.Text;

using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>Builds the HTTP/2 CONNECT's fields for a tunnel to <c>host:443</c> through a proxy on this computer.</summary>
internal static class Http2ConnectFields
{
    internal static IReadOnlyList<HeaderField> Of(string host, string? proxyAuthorization = null, string? userAgent = null, params string[] proxyHeaders) =>
        Http2ProxyTunnelConnection.ConnectHeaderFields(
            host,
            443,
            new ProxyEndpoint(ProxyKind.Https, "127.0.0.1", 8443, null),
            new HttpProxyTunnelOptions(userAgent, Encoding.UTF8) { ProxyHeaders = proxyHeaders },
            proxyAuthorization);
}

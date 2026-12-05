using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Resolution;
using Curl.Extension.ObliviousDoh.Http;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh;

/// <summary>
/// The resolver hook <c>--odoh-proxy</c> and <c>--odoh-target</c> activate: it puts an
/// <see cref="ObliviousDohResolver" /> in place of curl's resolver, whose connections to the proxy and the target
/// resolve their own names with curl's resolver, honour the transfer's <c>--resolve</c> and <c>--connect-to</c>, and
/// verify the certificate against the transfer's <c>--cacert</c>/<c>--capath</c> (or not at all under <c>-k</c>;
/// without the revocation check under <c>--ssl-no-revoke</c>), else the system's trust store, as <c>--doh-url</c> does
/// (BL-6389).
/// </summary>
/// <param name="endpoints">The proxy and the target.</param>
/// <param name="tlsOptions">The transfer's trust settings; a default <see cref="TlsClientOptions" /> for the system store.</param>
/// <param name="connectionOverrides">The transfer's <c>--resolve</c> and <c>--connect-to</c> values.</param>
internal sealed class ObliviousDohResolverHook(ObliviousDohEndpoints endpoints, TlsClientOptions tlsOptions, ExtensionConnectionOverrides connectionOverrides) : IResolverHook
{
    /// <inheritdoc />
    public ExtensionOption Option => ObliviousDohExtension.ProxyOption;

    /// <summary>Gets the proxy and the target.</summary>
    public ObliviousDohEndpoints Endpoints => endpoints;

    /// <summary>Gets the TLS options the proxy's and the target's certificates are verified with.</summary>
    public TlsClientOptions TlsOptions => tlsOptions;

    /// <summary>Gets the transfer's <c>--resolve</c> and <c>--connect-to</c> values the connections honour.</summary>
    public ExtensionConnectionOverrides ConnectionOverrides => connectionOverrides;

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver)
    {
        ArgumentNullException.ThrowIfNull(curlResolver);
        var tlsProvider = new SslStreamTlsProvider(TlsOptions, TimeProvider.System);
        var connector = new TcpConnector(
            curlResolver,
            new TcpDialer(),
            tlsProvider,
            TimeProvider.System,
            resolveOverrides: ResolveOverrides.Parse(ConnectionOverrides.ResolveEntries),
            connectToMappings: new ConnectToMappings(ConnectionOverrides.ConnectToMappings));
        return new ObliviousDohResolver(new ObliviousDohHttpClient(connector), endpoints);
    }
}

using Curl.Core;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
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
/// (BL-6389). Each request goes through the proxy the host's selector chooses for its URL, reached through
/// <c>--preproxy</c> and verified with the <c>--proxy-*</c> trust settings as the transfer's is, and never directly when
/// that proxy fails (ADR-1701). A certificate curl accepts then goes through the option group's certificate checks
/// (<c>--mldsa-verify</c>, <c>--require-sct</c>, <c>--dane</c>, ADR-1703).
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

    /// <summary>
    /// Gets the TLS options an HTTPS proxy's certificate is verified with: <c>--proxy-insecure</c>, <c>--proxy-cacert</c>,
    /// <c>--proxy-capath</c>, <c>--proxy-pinnedpubkey</c> and <c>--proxy-cert</c>.
    /// </summary>
    public TlsClientOptions ProxyTlsOptions { get; init; } = new();

    /// <summary>Gets what opens the TCP connections: the network, unless a test gives another.</summary>
    internal ITcpDialer Dialer { get; init; } = new TcpDialer();

    /// <summary>Gets the transfer's <c>--resolve</c> and <c>--connect-to</c> values the connections honour.</summary>
    public ExtensionConnectionOverrides ConnectionOverrides => connectionOverrides;

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver) =>
        ResolverOver(curlResolver, ResolverHookServices.None);

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver, ResolverHookServices services)
    {
        ArgumentNullException.ThrowIfNull(curlResolver);
        ITlsProvider tlsProvider = TlsProviderUnder(services.CertificateChecks);
        var connector = new TcpConnector(
            curlResolver,
            Dialer,
            tlsProvider,
            TimeProvider.System,
            resolveOverrides: ResolveOverrides.Parse(ConnectionOverrides.ResolveEntries),
            connectToMappings: new ConnectToMappings(ConnectionOverrides.ConnectToMappings),
            proxyTlsProvider: new SslStreamTlsProvider(ProxyTlsOptions, TimeProvider.System),
            preProxy: PreProxyOf(ConnectionOverrides.PreProxy));
        return new ObliviousDohResolver(new ObliviousDohHttpClient(services.CertificateChecks.ConnectorOver(connector)) { SelectProxy = services.SelectProxy }, endpoints);
    }

    // Under a check no session is resumed, since a resumed handshake may carry no certificate to check, which SslStream cannot promise (ADR-1690).
    private ITlsProvider TlsProviderUnder(CertificateCheckHooks checks) =>
        checks.Hooks.Count == 0
            ? new SslStreamTlsProvider(TlsOptions, TimeProvider.System)
            : new HandBuiltTlsProvider(TlsOptions with { ResumesOnlyFtpControlSession = true }, TimeProvider.System);

    /// <summary>
    /// Gives the SOCKS proxy an HTTP or HTTPS proxy is reached through, read as curl reads <c>--preproxy</c>, with no scheme
    /// as SOCKS4. Text curl cannot use gives <see langword="null" />: the selector has then failed every request already.
    /// </summary>
    /// <param name="preProxyText">The <c>--preproxy</c> value, or <see langword="null" />.</param>
    /// <returns>The pre-proxy, or <see langword="null" /> for none.</returns>
    internal static ProxyEndpoint? PreProxyOf(string? preProxyText) =>
        !string.IsNullOrEmpty(preProxyText) && ProxyUrlParser.TryParse(preProxyText, ProxyKind.Socks4, out ProxyEndpoint? preProxy, out _)
            ? preProxy
            : null;
}

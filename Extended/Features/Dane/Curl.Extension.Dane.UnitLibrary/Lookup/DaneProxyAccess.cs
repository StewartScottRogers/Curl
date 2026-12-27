using Curl.Core;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Dane.Lookup;

/// <summary>
/// How the TLSA lookups get through a proxy (ADR-2004): which proxy the transfer's options select for the resolver, and
/// the settings that proxy is reached with, as a DNS-over-TLS resolver's are (ADR-1716).
/// </summary>
/// <param name="TlsOptions">
/// The options an HTTPS proxy's certificate is verified with: <c>--proxy-insecure</c>, <c>--proxy-cacert</c>,
/// <c>--proxy-capath</c>, <c>--proxy-pinnedpubkey</c> and <c>--proxy-cert</c>.
/// </param>
/// <param name="PreProxy">The SOCKS proxy an HTTP or HTTPS proxy is reached through (<c>--preproxy</c>), or <see langword="null" />.</param>
internal sealed record DaneProxyAccess(TlsClientOptions TlsOptions, ProxyEndpoint? PreProxy)
{
    /// <summary>Reads the access from the transfer's options.</summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The access.</returns>
    public static DaneProxyAccess From(ExtensionOptionValues values)
    {
        ExtensionTlsTrust trust = values.TlsTrust;
        ExtensionClientCertificates certificates = values.ClientCertificates;
        TlsClientOptions tlsOptions = new(
            trust.ProxyInsecure,
            CaCertificateFile: trust.ProxyCaCertificateFile,
            CaCertificateDirectory: trust.ProxyCaCertificateDirectory,
            ClientCertificate: certificates.ProxyCertificate,
            PrivateKey: certificates.ProxyKey,
            CertificateType: certificates.ProxyCertificateType,
            PinnedPublicKey: trust.ProxyPinnedPublicKey);
        return new DaneProxyAccess(tlsOptions, PreProxyOf(values.ConnectionOverrides.PreProxy));
    }

    /// <summary>Chooses the proxy for the resolver by the URL that stands for it, <c>https://host:port/</c>.</summary>
    /// <param name="selectProxy">The host's selector.</param>
    /// <param name="resolver">The recursive resolver <c>--dane</c> named.</param>
    /// <param name="proxy">The proxy, or <see langword="null" /> to ask the resolver directly or on a failure.</param>
    /// <returns><see langword="false" /> when the proxy that applies cannot be used, or the host fits in no URL: the lookup must fail and connect nowhere.</returns>
    public static bool TrySelect(EndpointProxySelector selectProxy, DaneResolverAddress resolver, out ProxyEndpoint? proxy)
    {
        proxy = null;
        string authority = resolver.Host.Contains(':', StringComparison.Ordinal) ? $"[{resolver.Host}]" : resolver.Host;
        return Uri.TryCreate($"https://{authority}:{resolver.Port}/", UriKind.Absolute, out Uri? url) && selectProxy(url, out proxy, out _);
    }

    /// <summary>Gives the path through <paramref name="proxy" />: TCP connections in its tunnels, and no UDP.</summary>
    /// <param name="proxy">The proxy.</param>
    /// <param name="proxyResolver">Resolves the proxy's name, and the resolver's own for a SOCKS proxy that takes only addresses.</param>
    /// <param name="dialer">Opens the TCP connections to the proxy.</param>
    /// <returns>The path. Nothing on it is ever opened directly to the resolver.</returns>
    public CertificateCheckTunnel PathThrough(ProxyEndpoint proxy, IDnsResolver proxyResolver, ITcpDialer dialer) =>
        CertificateCheckTunnel.CarryingStreamsOnly(new ProxiedConnector(
            new TcpConnector(
                proxyResolver,
                dialer,
                new SslStreamTlsProvider(new TlsClientOptions(), TimeProvider.System),
                TimeProvider.System,
                proxyTlsProvider: new SslStreamTlsProvider(TlsOptions, TimeProvider.System),
                preProxy: PreProxy),
            proxy));

    // Read as curl reads --preproxy, with no scheme as SOCKS4. Text curl cannot use gives none: the selector has then failed every lookup already.
    private static ProxyEndpoint? PreProxyOf(string? text) =>
        !string.IsNullOrEmpty(text) && ProxyUrlParser.TryParse(text, ProxyKind.Socks4, out ProxyEndpoint? preProxy, out _) ? preProxy : null;

    private sealed class ProxiedConnector(TcpConnector connector, ProxyEndpoint proxy) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            connector.ConnectAsync(target with { Proxy = proxy }, cancellationToken);
    }
}

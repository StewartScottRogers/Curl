using Curl.Core;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns;

/// <summary>
/// How a resolver's connection to its own DNS server gets through a proxy (ADR-1716): which proxy the transfer's options
/// select for the server, and the settings that proxy is reached with, as Oblivious DoH's are (ADR-1701).
/// </summary>
/// <param name="TlsOptions">
/// The options an HTTPS proxy's certificate is verified with: <c>--proxy-insecure</c>, <c>--proxy-cacert</c>,
/// <c>--proxy-capath</c>, <c>--proxy-pinnedpubkey</c> and <c>--proxy-cert</c>.
/// </param>
/// <param name="PreProxy">The SOCKS proxy an HTTP or HTTPS proxy is reached through (<c>--preproxy</c>), or <see langword="null" />.</param>
internal sealed record EncryptedDnsProxyAccess(TlsClientOptions TlsOptions, ProxyEndpoint? PreProxy)
{
    /// <summary>Gets the access of a transfer with no proxy trust options and no <c>--preproxy</c>.</summary>
    public static EncryptedDnsProxyAccess Default { get; } = new(new TlsClientOptions(), null);

    /// <summary>Reads the access from the transfer's options.</summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The access.</returns>
    public static EncryptedDnsProxyAccess From(ExtensionOptionValues values)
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
        return new EncryptedDnsProxyAccess(tlsOptions, PreProxyOf(values.ConnectionOverrides.PreProxy));
    }

    /// <summary>
    /// Chooses the proxy for a server by the URL that stands for it, <c>https://host:port/</c>, since the connection to it is
    /// TLS.
    /// </summary>
    /// <param name="selectProxy">The host's selector.</param>
    /// <param name="host">The server's host name or address, an IPv6 one without brackets.</param>
    /// <param name="port">The server's port.</param>
    /// <param name="proxy">The proxy, or <see langword="null" /> to connect directly or on a failure.</param>
    /// <returns><see langword="false" /> when the proxy that applies cannot be used, or the host fits in no URL: the lookup must fail and connect nowhere.</returns>
    public static bool TrySelect(EndpointProxySelector selectProxy, string host, int port, out ProxyEndpoint? proxy)
    {
        proxy = null;
        string authority = host.Contains(':', StringComparison.Ordinal) ? $"[{host}]" : host;
        return Uri.TryCreate($"https://{authority}:{port}/", UriKind.Absolute, out Uri? url) && selectProxy(url, out proxy, out _);
    }

    /// <summary>Gives a connector that reaches a target directly, or through its <see cref="ConnectTarget.Proxy" /> with these settings.</summary>
    /// <param name="curlResolver">Resolves the server's and the proxy's names.</param>
    /// <param name="dialer">Opens the TCP connections.</param>
    /// <param name="tlsProvider">Secures a target that asks for TLS.</param>
    /// <returns>The connector.</returns>
    public TcpConnector ConnectorOver(IDnsResolver curlResolver, ITcpDialer dialer, ITlsProvider tlsProvider) =>
        new(curlResolver, dialer, tlsProvider, TimeProvider.System, proxyTlsProvider: new SslStreamTlsProvider(TlsOptions, TimeProvider.System), preProxy: PreProxy);

    // Read as curl reads --preproxy, with no scheme as SOCKS4. Text curl cannot use gives none: the selector has then failed every lookup already.
    private static ProxyEndpoint? PreProxyOf(string? text) =>
        !string.IsNullOrEmpty(text) && ProxyUrlParser.TryParse(text, ProxyKind.Socks4, out ProxyEndpoint? preProxy, out _) ? preProxy : null;
}

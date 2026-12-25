using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverTls;

/// <summary>
/// What <c>--dns-over-tls</c> supplies in place of curl's resolver (ADR-1064): a <see cref="DnsOverTlsResolver" />
/// that dials the server over TCP, resolving the server's own name with curl's resolver, and checks its
/// certificate against the transfer's <c>--cacert</c>/<c>--capath</c> (or not at all under <c>-k</c>; without the revocation check under <c>--ssl-no-revoke</c>), else the system's trust store, and then with the option group's certificate checks (<c>--mldsa-verify</c>, <c>--require-sct</c>, <c>--dane</c>, ADR-1703).
/// The connection goes through a tunnel of the proxy the host's selector chooses for the server, and never directly when that proxy fails (ADR-1716).
/// </summary>
/// <param name="server">The server the option named.</param>
/// <param name="tlsOptions">The transfer's trust settings (<c>--cacert</c>, <c>--capath</c>, <c>-k</c>, <c>--ssl-no-revoke</c>) the certificate is verified with; <see langword="null" /> for the system store.</param>
internal sealed class DnsOverTlsResolverHook(DnsOverTlsServer server, TlsClientOptions? tlsOptions = null) : IResolverHook
{
    /// <inheritdoc />
    public ExtensionOption Option => EncryptedDnsExtension.DnsOverTlsOption;

    /// <summary>Gets the TLS options the server's certificate is verified with.</summary>
    public TlsClientOptions TlsOptions { get; } = tlsOptions ?? new TlsClientOptions();

    /// <summary>Gets the server the option named.</summary>
    public DnsOverTlsServer Server => server;

    /// <summary>Gets the settings a proxy is reached with.</summary>
    public EncryptedDnsProxyAccess ProxyAccess { get; init; } = EncryptedDnsProxyAccess.Default;

    /// <summary>Gets what opens the TCP connections: the network, unless a test gives another.</summary>
    internal ITcpDialer Dialer { get; init; } = new TcpDialer();

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver) =>
        ResolverOver(curlResolver, ResolverHookServices.None);

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver, ResolverHookServices services)
    {
        ArgumentNullException.ThrowIfNull(curlResolver);
        CertificateCheckHooks checks = services.CertificateChecks;
        ITlsProvider tlsProvider = TlsProviderUnder(checks);

        // Both go through the same checks: the connector tells them the port of the connection the provider secures (ADR-1141).
        IConnector connector = checks.ConnectorOver(ProxyAccess.ConnectorOver(curlResolver, Dialer, tlsProvider));
        return new DnsOverTlsResolver(connector, checks.TlsProviderOver(tlsProvider), server) { SelectProxy = services.SelectProxy };
    }

    // Under a check no session is resumed, since a resumed handshake may carry no certificate to check, which SslStream cannot promise (ADR-1690).
    private ITlsProvider TlsProviderUnder(CertificateCheckHooks checks) =>
        checks.Hooks.Count == 0
            ? new SslStreamTlsProvider(TlsOptions, TimeProvider.System)
            : new HandBuiltTlsProvider(TlsOptions with { ResumesOnlyFtpControlSession = true }, TimeProvider.System);
}

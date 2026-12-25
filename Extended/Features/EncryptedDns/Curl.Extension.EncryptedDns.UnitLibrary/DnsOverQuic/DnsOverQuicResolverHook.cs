using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// What <c>--dns-over-quic</c> supplies in place of curl's resolver (ADR-1064): a <see cref="DnsOverQuicResolver" />
/// that opens a UDP channel to the server, resolving the server's own name with curl's resolver, and checks its
/// certificate through <see cref="SslStreamTlsProvider" /> as <c>--dns-over-tls</c> does: against the transfer's
/// <c>--cacert</c>/<c>--capath</c> (or not at all under <c>-k</c>; without the revocation check under <c>--ssl-no-revoke</c>),
/// else the system's trust store (ADR-1810), then with the option group's certificate checks (<c>--mldsa-verify</c>,
/// <c>--require-sct</c>, <c>--dane</c>, ADR-1695).
/// The datagrams go through the proxy the host's selector chooses for the server, and never directly when that proxy fails (ADR-1716).
/// </summary>
/// <param name="server">The server the option named.</param>
/// <param name="tlsOptions">The transfer's trust settings (<c>--cacert</c>, <c>--capath</c>, <c>-k</c>, <c>--ssl-no-revoke</c>) the certificate is verified with; <see langword="null" /> for the system store.</param>
internal sealed class DnsOverQuicResolverHook(DnsOverQuicServer server, TlsClientOptions? tlsOptions = null) : IResolverHook
{
    /// <inheritdoc />
    public ExtensionOption Option => EncryptedDnsExtension.DnsOverQuicOption;

    /// <summary>Gets the TLS options the server's certificate is verified with.</summary>
    public TlsClientOptions TlsOptions { get; } = tlsOptions ?? new TlsClientOptions();

    /// <summary>Gets the server the option named.</summary>
    public DnsOverQuicServer Server => server;

    /// <summary>Gets the settings a proxy is reached with.</summary>
    public EncryptedDnsProxyAccess ProxyAccess { get; init; } = EncryptedDnsProxyAccess.Default;

    /// <summary>Gets what opens the TCP connections to a proxy: the network, unless a test gives another.</summary>
    internal ITcpDialer Dialer { get; init; } = new TcpDialer();

    /// <summary>Gets what opens a UDP channel to one server address: a socket, unless a test gives another.</summary>
    internal Func<IPEndPoint, IDatagramChannel>? OpenChannel { get; init; }

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver) =>
        ResolverOver(curlResolver, ResolverHookServices.None);

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver, ResolverHookServices services)
    {
        ArgumentNullException.ThrowIfNull(curlResolver);
        ProxySelectingDatagramConnector connector = new(
            DirectConnectorOver(curlResolver),
            ProxyAccess.ConnectorOver(curlResolver, Dialer, new SslStreamTlsProvider(new TlsClientOptions(), TimeProvider.System)),
            services.SelectProxy);
        return new DnsOverQuicResolver(connector, ServerJudgeUnder(services.CertificateChecks), server, TimeProvider.System);
    }

    /// <summary>
    /// Gives what opens the UDP channel to the server when no proxy is selected. It moves to the server name's next
    /// address when one refuses, on every platform, as the DNS-over-TLS connection does (BL-7165).
    /// </summary>
    /// <param name="curlResolver">Resolves the server's own name.</param>
    /// <returns>The connector.</returns>
    private UdpDatagramConnector DirectConnectorOver(IDnsResolver curlResolver) => OpenChannel is null
        ? new(curlResolver, TimeProvider.System) { MovesToNextAddressAfterRefusal = true }
        : new(curlResolver, TimeProvider.System, OpenChannel) { MovesToNextAddressAfterRefusal = true };

    /// <summary>Gives the TLS provider that judges the server's chain: with <see cref="TlsOptions" />, then <paramref name="certificateChecks" />.</summary>
    /// <param name="certificateChecks">The certificate checks the option group activated.</param>
    /// <returns>The provider.</returns>
    internal ITlsProvider ServerJudgeUnder(CertificateCheckHooks certificateChecks) =>
        certificateChecks.TlsProviderOver(new SslStreamTlsProvider(TlsOptions, TimeProvider.System));
}

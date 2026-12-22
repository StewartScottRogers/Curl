using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// What <c>--dns-over-quic</c> supplies in place of curl's resolver (ADR-1064): a <see cref="DnsOverQuicResolver" />
/// that opens a UDP channel to the server, resolving the server's own name with curl's resolver, and checks its
/// certificate against the system's trust store through <see cref="SslStreamTlsProvider" />,
/// then with the option group's certificate checks (<c>--mldsa-verify</c>, <c>--require-sct</c>, <c>--dane</c>, ADR-1695).
/// </summary>
/// <param name="server">The server the option named.</param>
internal sealed class DnsOverQuicResolverHook(DnsOverQuicServer server) : IResolverHook
{
    /// <inheritdoc />
    public ExtensionOption Option => EncryptedDnsExtension.DnsOverQuicOption;

    /// <summary>Gets the server the option named.</summary>
    public DnsOverQuicServer Server => server;

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver) =>
        ResolverOver(curlResolver, CertificateCheckHooks.None);

    /// <inheritdoc />
    public IDnsResolver ResolverOver(IDnsResolver curlResolver, CertificateCheckHooks certificateChecks)
    {
        ArgumentNullException.ThrowIfNull(curlResolver);
        return new DnsOverQuicResolver(new UdpDatagramConnector(curlResolver, TimeProvider.System), ServerJudgeUnder(certificateChecks), server, TimeProvider.System);
    }

    /// <summary>Gives the TLS provider that judges the server's chain: curl's defaults, then <paramref name="certificateChecks" />.</summary>
    /// <param name="certificateChecks">The certificate checks the option group activated.</param>
    /// <returns>The provider.</returns>
    internal static ITlsProvider ServerJudgeUnder(CertificateCheckHooks certificateChecks) =>
        certificateChecks.TlsProviderOver(new SslStreamTlsProvider(new TlsClientOptions(), TimeProvider.System));
}

using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Dane.Lookup;
using Curl.Extension.Dane.Tlsa;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Dane;

/// <summary>
/// Refuses a chain curl accepted when the server's TLSA records, validated with DNSSEC, say it must not stand
/// (ADR-1156, RFC 6698 section 4.1): when they are bogus, when no usable answer came, or when they are secure and have
/// usable records none of which matches the chain. A proved-insecure zone, a proved absence of TLSA records, a set
/// with no usable records and a server named by an IP address leave the chain to curl's own verification.
/// </summary>
/// <param name="resolver">The <c>--dane</c> value naming the recursive resolver.</param>
/// <param name="timeProvider">The clock the certificates that issued the server's are checked against.</param>
/// <param name="lookupThrough">Builds the lookup that queries a resolver, through the tunnel or proxy path when one is given.</param>
internal sealed class DaneCheckHook(string resolver, TimeProvider timeProvider, Func<DaneResolverAddress, CertificateCheckTunnel?, TlsaLookup> lookupThrough) : ICertificateCheckHook
{
    private CertificateCheckTunnel? _tunnel;

    private EndpointProxySelector _selectProxy = EndpointProxySelection.Always(null);

    /// <summary>Gets how the lookups get through the proxy selected for the resolver (ADR-2004).</summary>
    public DaneProxyAccess ProxyAccess { get; init; } = new(new TlsClientOptions(), null);

    /// <inheritdoc />
    public ExtensionOption Option => DaneExtension.Option;

    /// <inheritdoc />
    public void LookUpThrough(CertificateCheckTunnel tunnel) => _tunnel = tunnel;

    /// <inheritdoc />
    public void LookUpThroughProxyOf(EndpointProxySelector selectProxy) => _selectProxy = selectProxy;

    /// <inheritdoc />
    public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
        RefusalOfAsync(peerCertificates, host, port, ServerTransport.Tcp, cancellationToken);

    /// <inheritdoc />
    public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(peerCertificates);
        ArgumentNullException.ThrowIfNull(host);
        if (DaneResolverAddress.Parse(resolver) is not { } address)
        {
            return ValueTask.FromResult<string?>($"DANE: the resolver {resolver} is not a host, host:port or [IPv6]:port");
        }

        if (IPAddress.TryParse(host, out _))
        {
            return ValueTask.FromResult<string?>(null);
        }

        if (port is not { } serverPort)
        {
            return ValueTask.FromResult<string?>($"DANE: the port of the connection to {host} is unknown, so its TLSA records cannot be looked up");
        }

        return RefusalByRecordsAsync(peerCertificates, address, host, serverPort, transport, cancellationToken);
    }

    private async ValueTask<string?> RefusalByRecordsAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, DaneResolverAddress address, string host, int serverPort, ServerTransport transport, CancellationToken cancellationToken)
    {
        string name = TlsaLookup.NameOf(host, serverPort, transport);
        if (!TryChoosePath(address, out CertificateCheckTunnel? path, out string throughProxy))
        {
            return $"DANE: the proxy for the resolver {resolver} cannot be used, so {name}'s TLSA records cannot be looked up";
        }

        TlsaLookupResult result;
        try
        {
            result = await lookupThrough(address, path).LookupAsync(host, serverPort, transport, cancellationToken).ConfigureAwait(false);
        }
        catch (ArgumentException)
        {
            return $"DANE: {name} is not a DNS name, so its TLSA records cannot be looked up";
        }

        return result.Status == TlsaLookupStatus.Failed
            ? $"DANE: the resolver {resolver} gave no usable answer for {name}'s TLSA records{throughProxy}"
            : RefusalOf(result, peerCertificates, host, name);
    }

    // The tunnel comes first; else the proxy selected for the resolver; else none, to ask it directly. False: a proxy applies that cannot be used.
    private bool TryChoosePath(DaneResolverAddress address, out CertificateCheckTunnel? path, out string throughProxy)
    {
        path = _tunnel;
        throughProxy = string.Empty;
        if (path is not null)
        {
            return true;
        }

        if (!DaneProxyAccess.TrySelect(_selectProxy, address, out ProxyEndpoint? proxy))
        {
            return false;
        }

        if (proxy is not null)
        {
            path = ProxyAccess.PathThrough(proxy, new SystemDnsResolver(), new TcpDialer());
            throughProxy = $" through the proxy {proxy.Host}:{proxy.Port}";
        }

        return true;
    }

    private string? RefusalOf(TlsaLookupResult result, IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, string name)
    {
        if (result.Status == TlsaLookupStatus.Secure)
        {
            return TlsaCertificateMatcher.Match([.. peerCertificates.Select(certificate => certificate.ToArray())], result.Records, host, timeProvider.GetUtcNow()) == TlsaMatchResult.NoMatch
                ? $"DANE: no TLSA record of {name} matches the server's certificate chain"
                : null;
        }

        return result.Status == TlsaLookupStatus.Bogus
            ? $"DANE: the DNSSEC validation of {name}'s TLSA records failed (bogus)"
            : null;
    }
}

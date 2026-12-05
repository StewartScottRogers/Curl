using System.Net;
using Curl.Extension.ObliviousDoh.Encryption;
using Curl.Extension.ObliviousDoh.Http;
using Curl.Extension.ObliviousDoh.Wire;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh;

/// <summary>
/// Looks host names up over Oblivious DoH (RFC 9230): fetches the target's configs once, then for each name
/// encrypts an AAAA and an A query to the target's key and POSTs each through the proxy, returning the AAAA
/// addresses then the A addresses. Any failure gives no addresses, which the connector reports as exit 6; when the
/// proxy or the target could not be reached, or its certificate was not trusted, the failure says which (BL-6389).
/// </summary>
/// <param name="client">Sends the HTTP requests.</param>
/// <param name="endpoints">The proxy and the target.</param>
public sealed class ObliviousDohResolver(ObliviousDohHttpClient client, ObliviousDohEndpoints endpoints) : IDnsResolverWithFailureReason
{
    private ObliviousDohConfig? config;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
        (await ResolveWithFailureReasonAsync(host, cancellationToken).ConfigureAwait(false)).Addresses;

    /// <inheritdoc />
    public async ValueTask<DnsResolution> ResolveWithFailureReasonAsync(string host, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? literal))
        {
            return new DnsResolution([literal], DnsLookupFailure.None);
        }

        DnsLookupFailure failure = DnsLookupFailure.None;
        if (config is null)
        {
            (config, failure) = await FetchConfigAsync(cancellationToken).ConfigureAwait(false);
        }

        if (config is null)
        {
            return new DnsResolution([], failure);
        }

        (IReadOnlyList<IPAddress> aaaa, DnsLookupFailure aaaaFailure) = await AskAsync(config, host, DnsRecordType.Aaaa, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<IPAddress> a, DnsLookupFailure aFailure) = await AskAsync(config, host, DnsRecordType.A, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<IPAddress> addresses = [.. aaaa, .. a];
        return new DnsResolution(addresses, addresses.Count > 0 ? DnsLookupFailure.None : aaaaFailure != DnsLookupFailure.None ? aaaaFailure : aFailure);
    }

    private async ValueTask<(ObliviousDohConfig? Config, DnsLookupFailure Failure)> FetchConfigAsync(CancellationToken cancellationToken)
    {
        ObliviousDohExchange exchange = await client.ExchangeAsync(endpoints.ConfigsUri, null, cancellationToken).ConfigureAwait(false);
        return (exchange.Response is { StatusCode: 200 } response ? ObliviousDohConfig.SelectFrom(response.Body) : null, FailureOf(exchange.ConnectFailure, proxy: false));
    }

    private async ValueTask<(IReadOnlyList<IPAddress> Addresses, DnsLookupFailure Failure)> AskAsync(ObliviousDohConfig target, string host, DnsRecordType recordType, CancellationToken cancellationToken)
    {
        DnsQueryEncoding encoding = DnsQueryEncoder.Encode(host, recordType);
        ObliviousDohQuery? query = encoding.Failure == DnsMessageFailure.None ? ObliviousDohQuery.Seal(target, encoding.Bytes) : null;
        if (query is null)
        {
            return ([], DnsLookupFailure.None);
        }

        using (query)
        {
            ObliviousDohExchange exchange = await client.ExchangeAsync(endpoints.ProxyRequestUri, query.Message, cancellationToken).ConfigureAwait(false);
            byte[]? answer = exchange.Response is { StatusCode: 200 } response ? query.OpenResponse(response.Body) : null;
            return (answer is null ? [] : DnsAnswerDecoder.Decode(answer, recordType).Addresses, FailureOf(exchange.ConnectFailure, proxy: true));
        }
    }

    private static DnsLookupFailure FailureOf(ObliviousDohConnectFailure failure, bool proxy) => (failure, proxy) switch
    {
        (ObliviousDohConnectFailure.Unreachable, true) => DnsLookupFailure.ObliviousDohProxyUnreachable,
        (ObliviousDohConnectFailure.CertificateNotTrusted, true) => DnsLookupFailure.ObliviousDohProxyCertificateNotTrusted,
        (ObliviousDohConnectFailure.Unreachable, false) => DnsLookupFailure.ObliviousDohTargetUnreachable,
        (ObliviousDohConnectFailure.CertificateNotTrusted, false) => DnsLookupFailure.ObliviousDohTargetCertificateNotTrusted,
        _ => DnsLookupFailure.None,
    };
}

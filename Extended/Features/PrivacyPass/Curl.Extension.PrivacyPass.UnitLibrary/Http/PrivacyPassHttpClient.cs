using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.PrivacyPass.Http;

/// <summary>
/// Sends one <see cref="PrivacyPassHttpRequest"/> to an issuer over a connection the <see cref="IConnector"/>
/// opens, through the proxy chosen for the request's own URL unless the no-proxy list exempts its host (ADR-1662, ADR-1691),
/// with TLS for <c>https</c> that checks the server whatever <c>-k</c> says, and reads the response whole, whatever its status.
/// </summary>
/// <remarks>
/// One request per connection, sent with <c>Connection: close</c>. Every failure is a failed <see cref="PrivacyPassHttpResult"/>,
/// never an exception, except cancellation.
/// </remarks>
/// <param name="connector">Opens the connection to the URL's host, or to the proxy.</param>
public sealed class PrivacyPassHttpClient(IConnector connector)
{
    /// <summary>
    /// Gets what chooses the proxy for each request by its own URL; by default none, to connect directly. A proxy it
    /// cannot use fails the request before any connection, with the selector's exit code.
    /// </summary>
    public EndpointProxySelector SelectProxy { get; init; } = EndpointProxySelection.Always(null);

    /// <summary>
    /// Gets the transfer's no-proxy list (<see cref="ITransferContext.NoProxy" />: <c>--noproxy</c> or <c>NO_PROXY</c>),
    /// or <see langword="null" /> to exempt no host.
    /// </summary>
    public string? NoProxy { get; init; }

    /// <summary>Sends <paramref name="request"/> and reads the response.</summary>
    /// <param name="request">The request; its URL must be an absolute <c>http</c> or <c>https</c> URL.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The response, or why none was read.</returns>
    public async Task<PrivacyPassHttpResult> SendAsync(PrivacyPassHttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var url = request.Url;
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            return PrivacyPassHttpResult.Failed(
                PrivacyPassHttpFailure.UnsupportedEndpoint, CurlExitCode.UnsupportedProtocol, $"The URL \"{url}\" is not an http or https URL.");
        }

        try
        {
            return PrivacyPassHttpResult.Received(await ConnectAndExchangeAsync(request, cancellationToken));
        }
        catch (PrivacyPassHttpException failure)
        {
            return PrivacyPassHttpResult.Failed(failure.Failure, failure.ExitCode, failure.Message);
        }
        catch (IOException failure)
        {
            return PrivacyPassHttpResult.Failed(PrivacyPassHttpFailure.ConnectionFailed, CurlExitCode.RecvError, failure.Message);
        }
    }

    private async Task<PrivacyPassHttpResponse> ConnectAndExchangeAsync(PrivacyPassHttpRequest request, CancellationToken cancellationToken)
    {
        var url = request.Url;
        if (!SelectProxy(url, out var proxy, out var unusableProxy))
        {
            throw new PrivacyPassHttpException(
                PrivacyPassHttpFailure.ConnectFailed, unusableProxy.ExitCode, $"Could not choose a proxy for {url.IdnHost}: {unusableProxy.ErrorMessage}");
        }

        var route = ProxiedEndpointRoute.For(url, proxy, NoProxy);
        var connect = await connector.ConnectAsync(route.Target, cancellationToken);
        await using var connection = connect.Connection
            ?? throw new PrivacyPassHttpException(PrivacyPassHttpFailure.ConnectFailed, connect.ExitCode, $"Could not connect to {url.IdnHost}: {connect.ErrorMessage}");
        return await PrivacyPassHttpExchange.ExchangeAsync(connection, request, route, cancellationToken);
    }
}

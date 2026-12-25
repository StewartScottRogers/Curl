using Curl.Extension.Abstractions.Connection;
using Curl.Extension.OAuth2.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2.Http;

/// <summary>
/// POSTs a form to a token or device authorization endpoint over a connection the <see cref="IConnector"/> opens, through
/// the proxy curl's options choose for the endpoint's own URL unless the no-proxy list exempts it (ADR-1621, ADR-1662), with TLS
/// for <c>https</c> that checks the server whatever <c>-k</c> says (ADR-1596), and reads the JSON response whole, whatever its status, so a 400 or 401 error response (RFC 6749
/// §5.2) can be read (ADR-1030).
/// </summary>
/// <remarks>
/// One request per connection, sent with <c>Connection: close</c>; the connection is never marked reusable. Every failure
/// is a failed <see cref="OAuth2HttpResult"/>, never an exception, except cancellation.
/// </remarks>
/// <param name="connector">Opens the connection to the endpoint.</param>
public sealed class OAuth2HttpClient(IConnector connector)
{
    /// <summary>
    /// Gets what signs the requests to the token endpoint with a DPoP proof (RFC 9449 §5), or <see langword="null"/> to
    /// sign none.
    /// </summary>
    internal OAuth2DpopTokenProver? DpopProver { get; init; }

    /// <summary>
    /// Gets what chooses the proxy for each request by its endpoint's own URL (<c>-x</c>, else the proxy variable of the
    /// endpoint's scheme, ADR-1662), which the request goes through unless <see cref="NoProxy" /> exempts its endpoint's
    /// host; by default none, to connect directly (EXT-202, ADR-1621). A proxy it cannot use fails the request before any
    /// connection, with the selector's exit code.
    /// </summary>
    public EndpointProxySelector SelectProxy { get; init; } = EndpointProxySelection.Always(null);

    /// <summary>
    /// Gets the transfer's no-proxy list (<see cref="ITransferContext.NoProxy" />: <c>--noproxy</c> or <c>NO_PROXY</c>),
    /// or <see langword="null" /> to exempt no host.
    /// </summary>
    public string? NoProxy { get; init; }

    /// <summary>
    /// Sends <paramref name="request"/> to <paramref name="endpoint"/> and reads the response; with a DPoP key, a request
    /// to the token endpoint carries a proof, and is sent once more when the endpoint asks for a new nonce.
    /// </summary>
    /// <param name="endpoint">The endpoint, an absolute <c>http</c> or <c>https</c> URL.</param>
    /// <param name="request">The form body and the <c>Authorization</c> value.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The response, or why none was read.</returns>
    public async Task<OAuth2HttpResult> PostFormAsync(Uri endpoint, OAuth2FormRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(request);
        return DpopProver is { } prover && prover.TokenEndpoint == endpoint
            ? await prover.PostAsync(request, signed => PostOnceAsync(endpoint, signed, cancellationToken))
            : await PostOnceAsync(endpoint, request, cancellationToken);
    }

    private async Task<OAuth2HttpResult> PostOnceAsync(Uri endpoint, OAuth2FormRequest request, CancellationToken cancellationToken)
    {
        if (!endpoint.IsAbsoluteUri || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            return OAuth2HttpResult.Failed(
                OAuth2HttpFailure.UnsupportedEndpoint, CurlExitCode.UnsupportedProtocol, $"The endpoint \"{endpoint}\" is not an http or https URL.");
        }

        try
        {
            return OAuth2HttpResult.Received(await SendAsync(endpoint, request, cancellationToken));
        }
        catch (OAuth2HttpException failure)
        {
            return OAuth2HttpResult.Failed(failure.Failure, failure.ExitCode, failure.Message);
        }
        catch (IOException failure)
        {
            return OAuth2HttpResult.Failed(OAuth2HttpFailure.ConnectionFailed, CurlExitCode.RecvError, failure.Message);
        }
    }

    private async Task<OAuth2HttpResponse> SendAsync(Uri endpoint, OAuth2FormRequest request, CancellationToken cancellationToken)
    {
        var route = RouteTo(endpoint);
        var requestBytes = OAuth2HttpRequestWriter.Write(endpoint, route, request);
        var connect = await connector.ConnectAsync(route.Target, cancellationToken);
        await using var connection = connect.Connection
            ?? throw new OAuth2HttpException(OAuth2HttpFailure.ConnectFailed, connect.ExitCode, $"Could not connect to {endpoint.IdnHost}: {connect.ErrorMessage}");
        return await OAuth2HttpExchange.ExchangeAsync(connection, requestBytes, cancellationToken);
    }

    /// <summary>
    /// Gives the route to <paramref name="endpoint" />: through the proxy <see cref="SelectProxy" /> chooses for it unless
    /// <see cref="NoProxy" /> exempts the endpoint's host (EXT-202, ADR-1621, EXT-220, ADR-1662), with TLS for <c>https</c>
    /// that checks the server certificate and host name even under the transfer's <c>-k</c>, which names trust for the
    /// transfer's own server, not for the endpoints the client secret and the token travel to (EXT-189, ADR-1596).
    /// </summary>
    /// <exception cref="OAuth2HttpException">The proxy text that applies to the endpoint cannot be used.</exception>
    internal ProxiedEndpointRoute RouteTo(Uri endpoint) =>
        SelectProxy(endpoint, out var proxy, out var unusableProxy)
            ? ProxiedEndpointRoute.For(endpoint, proxy, NoProxy)
            : throw new OAuth2HttpException(OAuth2HttpFailure.ConnectFailed, unusableProxy.ExitCode, $"Could not choose a proxy for {endpoint.IdnHost}: {unusableProxy.ErrorMessage}");
}

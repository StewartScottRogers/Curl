using Curl.Extended.Protocol.OciRegistry.Http;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.OciRegistry.Client;

/// <summary>
/// Follows the redirects a registry may answer a blob request or upload with, keeping the request's method and body (ADR-1875):
/// 307 and 308 for every method, and 301, 302 and 303 only for a <c>GET</c> or <c>HEAD</c>. The token is sent only
/// while a redirect stays on the registry's origin (scheme, host and port), since any other leads to storage that did not
/// issue it.
/// </summary>
/// <param name="session">Sends each request.</param>
/// <param name="redirectOptions">Its <c>--max-redirs</c> and <c>--proto-redir</c> bound the redirects followed.</param>
internal sealed class OciRedirectFollower(OciRegistrySession session, HttpRequestOptions redirectOptions)
{
    /// <summary>Follows <paramref name="response" />'s redirects to the response that is no redirect to follow.</summary>
    /// <param name="response">The registry's answer to the request.</param>
    /// <param name="request">The request it answers, without its token.</param>
    /// <param name="authorization">The <c>Authorization</c> value the registry's origin takes, or <see langword="null" />.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>That response, <paramref name="response" /> itself when it is none, and the URL that answered it.</returns>
    /// <exception cref="OciTransferException">A redirect could not be followed.</exception>
    public async Task<(OciHttpResponse Response, Uri Url)> FollowAsync(OciHttpResponse response, OciHttpRequest request, string? authorization, CancellationToken cancellationToken)
    {
        Uri url = request.Url;
        for (var redirects = 0; IsRedirectToFollow(request.Method, response.StatusCode); redirects++)
        {
            ThrowWhenRedirectLimitReached(redirects);
            url = RedirectTarget(url, response);
            ThrowWhenRedirectProtocolDisabled(url);
            response = await session.ReceiveAsync(
                request with { Url = url, Headers = HeadersFor(request, IsSameOrigin(request.Url, url) ? authorization : null) }, cancellationToken);
        }

        return (response, url);
    }

    private static List<KeyValuePair<string, string>> HeadersFor(OciHttpRequest request, string? authorization)
    {
        List<KeyValuePair<string, string>> headers = [.. request.Headers];
        if (authorization is not null)
        {
            headers.Add(new("Authorization", authorization));
        }

        return headers;
    }

    private static bool IsSameOrigin(Uri first, Uri second) =>
        Uri.Compare(first, second, UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0;

    // 301, 302 and 303 may turn a POST or PUT into a GET, which would upload nothing.
    private static bool IsRedirectToFollow(string method, int statusCode) =>
        statusCode is 307 or 308 || (method is "GET" or "HEAD" && IsMethodRewritingRedirect(statusCode));

    private static bool IsMethodRewritingRedirect(int statusCode) => statusCode is 301 or 302 or 303;

    private void ThrowWhenRedirectLimitReached(int redirectsFollowed)
    {
        if (redirectOptions.MaxRedirects >= 0 && redirectsFollowed >= redirectOptions.MaxRedirects)
        {
            throw new OciTransferException(CurlExitCode.TooManyRedirects, $"Maximum ({redirectOptions.MaxRedirects}) redirects followed");
        }
    }

    private void ThrowWhenRedirectProtocolDisabled(Uri target)
    {
        if (!redirectOptions.AllowsRedirectTo(target.Scheme))
        {
            throw new OciTransferException(CurlExitCode.UnsupportedProtocol, HttpRequestOptions.RedirectProtocolDisabledMessage(target.Scheme));
        }
    }

    private static Uri RedirectTarget(Uri url, OciHttpResponse response) =>
        response.FindHeader("Location") is { } location && Uri.TryCreate(url, location, out var target)
            ? target
            : throw new OciTransferException(CurlExitCode.WeirdServerReply, $"The registry answered {response.StatusCode} without a usable Location.");
}

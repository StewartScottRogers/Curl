using Curl.Api.Options;

namespace Curl.Api;

/// <summary>
/// The storage schemes that build and sign each request from the URL alone and refuse a user agent and cookies
/// (ADR-1557): on them a client-wide user agent or cookie store is a default the request did not ask for, so only the
/// request's own reaches the transfer (BL-6547).
/// </summary>
internal static class SignedStorageSchemes
{
    private static readonly string[] Schemes = ["s3", "gs", "az", "abfs", "abfss", "oci"];

    /// <summary>
    /// <paramref name="options"/> with the user agent set to <paramref name="request"/>'s own
    /// (<see cref="CurlRequest.Http"/>), or none, when the request's URL has a signed storage scheme, so neither
    /// <see cref="CurlClientOptions.UserAgent"/> nor the client's <see cref="CurlClientOptions.Http"/> one is refused
    /// there; unchanged for every other scheme.
    /// </summary>
    /// <param name="options">The handle's options, with the client's defaults and the request's records applied.</param>
    /// <param name="request">The request to perform.</param>
    /// <returns>The options to perform the request with.</returns>
    public static EasyOptions WithRequestUserAgentOnly(EasyOptions options, CurlRequest request) =>
        SignsRequestsOf(request.Url) ? options with { Http = options.Http with { UserAgent = request.Http?.UserAgent } } : options;

    /// <summary>Whether <paramref name="url"/> has a signed storage scheme, which refuses cookies and a user agent.</summary>
    /// <param name="url">A request's URL, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> for <c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>, <c>abfss</c> and <c>oci</c>, in any case.</returns>
    internal static bool SignsRequestsOf(string? url)
    {
        int colon = url?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        return colon > 0 && Schemes.Contains(url![..colon], StringComparer.OrdinalIgnoreCase);
    }
}

using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Finds an RTSP reply's redirect target, the next hop under <c>CURLOPT_FOLLOWLOCATION</c>: the first
/// non-empty <c>Location</c> header, which curl's shared header code (<c>Curl_http_header</c>) reads from an
/// RTSP reply as from an HTTP one (upstream test3233). An absolute value is kept as sent; any other is
/// resolved against the request URL by RFC 3986.
/// </summary>
internal static class RtspRedirectLocation
{
    private const string HeaderName = "Location";

    /// <summary>Finds where a reply redirects to.</summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="head">The reply's head.</param>
    /// <returns>The target, or <see langword="null" /> when no <c>Location</c> header has a value or a relative one cannot be resolved.</returns>
    internal static string? Find(CurlUrl requestUrl, RtspReplyHead head)
    {
        string? location = head.HeaderLines
            .FirstOrDefault(line => line.Key.Equals(HeaderName, StringComparison.OrdinalIgnoreCase) && line.Value.Length > 0)
            .Value;
        if (location is null)
        {
            return null;
        }

        if (Uri.TryCreate(location, UriKind.Absolute, out _))
        {
            return location;
        }

        return Uri.TryCreate(new Uri(requestUrl.OriginalString), location, out Uri? resolved) ? resolved.OriginalString : null;
    }
}

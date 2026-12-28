using Curl.Api.Codes;
using Curl.Api.EngineContracts.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// curl 8.22.0's <c>stripcredentials</c> (<c>src/tool_xattr.c</c>): the URL a <c>--xattr</c> file's
/// origin attribute stores, parsed with a guessed scheme, its user name and password cleared and read
/// back whole through the URL API (<see cref="ManagedCurlUrlHandle" />).
/// </summary>
public static class OriginUrlCredentials
{
    /// <summary>
    /// Removes the user name and password from <paramref name="url" /> and returns it normalised, as
    /// <c>curl_url_get</c> writes it (<c>https://localhost:45</c> comes back as
    /// <c>https://localhost:45/</c>).
    /// </summary>
    /// <param name="url">The URL, credentials and all.</param>
    /// <returns>
    /// The URL without credentials, or <see langword="null" /> where curl's function returns
    /// <c>NULL</c>: a URL the URL API rejects, such as an unsupported scheme or a bad host name.
    /// </returns>
    public static string? Strip(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        return StripParsedWith(url, CurlUrlFlags.GuessScheme);
    }

    private static string? StripParsedWith(string url, CurlUrlFlags flags)
    {
        using ManagedCurlUrlHandle handle = new();
        if (handle.Set(CurlUrlPart.Url, url, flags) != CurlUrlCode.Ok)
        {
            return null;
        }

        // Clearing a part and reading back a URL that parsed cannot fail, so curl's checks of
        // these three calls never fire; a failed get would leave the value null all the same.
        _ = handle.Set(CurlUrlPart.User, null, CurlUrlFlags.None);
        _ = handle.Set(CurlUrlPart.Password, null, CurlUrlFlags.None);
        _ = handle.Get(CurlUrlPart.Url, CurlUrlFlags.None, out string? stripped);
        return stripped;
    }

    /// <summary>
    /// The URL libcurl hands out as <c>CURLINFO_EFFECTIVE_URL</c> or <c>CURLINFO_REDIRECT_URL</c>: without the user name and
    /// password of a URL that has some, and exactly as it was otherwise. A value with no <c>//</c> after its scheme
    /// (<c>mailto:x@y</c>, <c>foo:bar@host:1/p</c>) names no authority, so its <c>@</c> is not user information and it
    /// is kept as is (curl 8.24.0, measured 2026-12-18, STD-490). A scheme curl does not serve loses its credentials
    /// too: <c>x://u:p@h/</c> is <c>x://h/</c> (STD-636).
    /// </summary>
    /// <param name="url">The URL, or <see langword="null" /> for none.</param>
    /// <returns>The URL without credentials; <see langword="null" /> for none.</returns>
    public static string? WithoutCredentialsOf(string? url) =>
        url is not null && HasCredentials(url) ? StripParsedWith(url, CurlUrlFlags.NonSupportScheme) : url;

    /// <summary>
    /// The URL a transfer hands out as <c>CURLINFO_EFFECTIVE_URL</c>: <see cref="WithoutCredentialsOf" /> it, but whole for a
    /// scheme only the host serves, where what stands before the <c>@</c> need not be a user name: <c>abfss://fs@account/path</c>
    /// names a file system there.
    /// </summary>
    /// <param name="url">The URL, or <see langword="null" /> for none.</param>
    /// <param name="hostSchemes">The schemes the host serves beyond libcurl's own.</param>
    /// <returns>The URL to hand out; <see langword="null" /> for none.</returns>
    public static string? EffectiveUrlOf(string? url, IReadOnlyList<string> hostSchemes)
    {
        ArgumentNullException.ThrowIfNull(hostSchemes);
        return url is not null && hostSchemes.Any(scheme => url.StartsWith(scheme + "://", StringComparison.OrdinalIgnoreCase))
            ? url
            : WithoutCredentialsOf(url);
    }

    private static bool HasCredentials(string url) =>
        url.Contains("://", StringComparison.Ordinal)
        && CurlUrl.TryParseForUrlApi(url, pathAsIs: false, default, out CurlUrl? parsed, out _)
        && (parsed.User is not null || parsed.Password is not null);
}

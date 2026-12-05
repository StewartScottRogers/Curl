using Curl.Api.Info;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Takes the user name and password out of the two URLs libcurl hands the tool as
/// <c>CURLINFO_EFFECTIVE_URL</c> and <c>CURLINFO_REDIRECT_URL</c>, so <c>%{url_effective}</c>, <c>%{redirect_url}</c>,
/// <c>%{urle.&lt;part&gt;}</c> and <c>%{json}</c> never print them while <c>%{url}</c> keeps them (curl 8.23.0,
/// measured 2026-12-04 with <c>http://u:p@host/get</c> and a <c>Location: http://user:secret@host/get</c>: both print
/// <c>http://host/get</c>, and <c>%{urle.user}</c> and <c>%{urle.password}</c> are empty; BL-6378).
/// </summary>
internal static class WriteOutUrlCredentials
{
    /// <summary>Returns <paramref name="info" /> with the credentials of its effective and redirect URLs removed.</summary>
    /// <param name="info">The transfer's info.</param>
    /// <returns>The info; a URL without a user name or password is left exactly as it was.</returns>
    internal static TransferInfo Strip(TransferInfo info) => info with
    {
        EffectiveUrl = StripFrom(info.EffectiveUrl)!,
        RedirectUrl = StripFrom(info.RedirectUrl),
    };

    private static string? StripFrom(string? url) =>
        url is not null && CurlUrl.TryParse(url, pathAsIs: false, out CurlUrl? parsed) && (parsed.User is not null || parsed.Password is not null)
            ? OriginUrlCredentials.Strip(url) ?? url
            : url;
}

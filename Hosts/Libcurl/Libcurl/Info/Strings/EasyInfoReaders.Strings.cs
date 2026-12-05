using Curl.Api.Info;
using Curl.Api.Options;
using Curl.Protocol.Abstractions;

namespace Libcurl.Info;

/// <summary>
/// The string, list and TLS pointer group's rows of <see cref="EasyInfoReaders"/>: each reads its
/// <c>CURLINFO_*</c> from the handle's <see cref="TransferInfo"/>, but <see cref="CurlInfo.Private"/>,
/// which reads <c>CURLOPT_PRIVATE</c> back from the options. Each reader is a named method in an explicit delegate, not a
/// lambda or a cached method group, so the coverage report adds no complexity or branch to this method for them.
/// </summary>
internal static partial class EasyInfoReaders
{
    static partial void AddStringReaders(Dictionary<CurlInfo, EasyInfoReader> readers)
    {
        readers[CurlInfo.EffectiveUrl] = new EasyInfoReader(ReadEffectiveUrl);
        readers[CurlInfo.EffectiveMethod] = new EasyInfoReader(ReadEffectiveMethod);
        readers[CurlInfo.RedirectUrl] = new EasyInfoReader(ReadRedirectUrl);
        readers[CurlInfo.ContentType] = new EasyInfoReader(ReadContentType);
        readers[CurlInfo.PrimaryIp] = new EasyInfoReader(ReadPrimaryIp);
        readers[CurlInfo.LocalIp] = new EasyInfoReader(ReadLocalIp);
        readers[CurlInfo.FtpEntryPath] = new EasyInfoReader(ReadFtpEntryPath);
        readers[CurlInfo.RtspSessionId] = new EasyInfoReader(ReadRtspSessionId);
        readers[CurlInfo.Scheme] = new EasyInfoReader(ReadScheme);
        readers[CurlInfo.Referer] = new EasyInfoReader(ReadReferer);
        readers[CurlInfo.Cainfo] = new EasyInfoReader(ReadCaInfo);
        readers[CurlInfo.Capath] = new EasyInfoReader(ReadCaPath);
        readers[CurlInfo.Private] = new EasyInfoReader(ReadPrivate);
        readers[CurlInfo.SslEngines] = new EasyInfoReader(ReadSslEngines);
        readers[CurlInfo.Cookielist] = new EasyInfoReader(ReadCookieList);
        readers[CurlInfo.Certinfo] = new EasyInfoReader(ReadCertInfo);
        readers[CurlInfo.TlsSslPtr] = new EasyInfoReader(ReadTlsSessionInfo);
        readers[CurlInfo.TlsSession] = new EasyInfoReader(ReadTlsSessionInfo);
    }

    private static object? ReadEffectiveUrl(TransferInfo info, EasyOptions options) => WithoutCredentials(AsUrlByteText(info.EffectiveUrl));

    private static object? ReadEffectiveMethod(TransferInfo info, EasyOptions options) => options.Transfer.CustomRequest ?? info.EffectiveMethod;

    private static object? ReadRedirectUrl(TransferInfo info, EasyOptions options) => WithoutCredentials(AsUrlByteText(info.RedirectUrl));

    // A URL carrying a Location's marked header bytes is handed out as libcurl 8.22.0's byte text (BL-3871).
    private static string? AsUrlByteText(string? url) =>
        url is null || !HeaderByteText.HasMarks(url) ? url : UrlByteText.ToText(System.Text.Encoding.Latin1.GetBytes(HeaderByteText.Unmark(url)));

    // curl 8.23.0 hands out both URLs without a user name or password: lib/getinfo.c effective_url() (CURLINFO_EFFECTIVE_URL) and lib/http.c follow_fake()
    // (the CURLINFO_REDIRECT_URL value) clear them through the URL API, so the stripping lives in libcurl, not only in the tool (BL-6414).
    // A URL without credentials is handed out exactly as it was.
    private static string? WithoutCredentials(string? url) =>
        url is not null && CurlUrl.TryParse(url, pathAsIs: false, out CurlUrl? parsed) && (parsed.User is not null || parsed.Password is not null)
            ? Curl.Engine.OriginUrlCredentials.Strip(url) ?? url
            : url;

    private static object? ReadContentType(TransferInfo info, EasyOptions options) => info.ContentType;

    private static object? ReadPrimaryIp(TransferInfo info, EasyOptions options) => info.PrimaryIp;

    private static object? ReadLocalIp(TransferInfo info, EasyOptions options) => info.LocalIp;

    private static object? ReadFtpEntryPath(TransferInfo info, EasyOptions options) => info.FtpEntryPath;

    private static object? ReadRtspSessionId(TransferInfo info, EasyOptions options) => info.RtspSessionId;

    private static object? ReadScheme(TransferInfo info, EasyOptions options) => info.Scheme;

    private static object? ReadReferer(TransferInfo info, EasyOptions options) => info.Referer;

    private static object? ReadCaInfo(TransferInfo info, EasyOptions options) => info.CaInfo;

    private static object? ReadCaPath(TransferInfo info, EasyOptions options) => info.CaPath;

    private static object? ReadPrivate(TransferInfo info, EasyOptions options) => options.Behaviour.Private;

    private static object? ReadSslEngines(TransferInfo info, EasyOptions options) => info.SslEngines;

    // A copy, as curl_easy_getinfo hands back a new slist: reading it is when the engine lists the cookies (upstream test506).
    private static object? ReadCookieList(TransferInfo info, EasyOptions options) => (IReadOnlyList<string>)[.. info.CookieList];

    private static object? ReadCertInfo(TransferInfo info, EasyOptions options) => info.CertInfo;

    // The native session pointer is always null: Curl's TLS is managed, so only the backend id is real (see CurlTlsSessionInfo).
    private static object? ReadTlsSessionInfo(TransferInfo info, EasyOptions options) =>
        new CurlTlsSessionInfo(info.TlsSslBackend, null);
}

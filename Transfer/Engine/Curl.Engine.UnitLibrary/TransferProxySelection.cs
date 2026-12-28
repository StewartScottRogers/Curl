using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using Curl.Api.Options.Proxy;
using Curl.Authentication;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Chooses the proxy one transfer goes through from the option group's <see cref="EasyProxyOptions" />
/// (<c>-x</c> or a <c>--socks</c> option, <c>--preproxy</c> and <c>--noproxy</c>), <c>-U</c> and the
/// proxy environment variables.
/// </summary>
/// <remarks>
/// <see cref="ProxySelector" /> picks the proxy (ADR-0024); <c>-U</c>/<c>--proxy-user</c> then
/// gives it a credential when the proxy URL has no user information, as curl 8.22.0 lets the
/// proxy URL's user and password win over <c>-U</c> (CGR-079, ADR-0825). The curl tool's <c>-U</c>
/// user and password are percent-decoded first, as curl 8.22.0 decodes them; a library handle's are
/// not (STD-202, BL-5883). The chosen proxy reaches both <see cref="ITransferContext.Proxy" />, which a
/// handler connecting over TCP hands to the connector's tunnel (ADR-0056), and
/// <see cref="Curl.Protocol.Abstractions.HttpRequestOptions.ForwardProxy" />, where the HTTP
/// handler forwards a plain <c>http</c> request itself and hands every other route to the
/// connector, which tunnels through HTTP, HTTPS and SOCKS proxies alike (BL-183, BL-212,
/// BL-213, BL-266). A <c>file</c> transfer never uses a proxy: it is not selected at all, so
/// even proxy text curl cannot use is ignored, as curl 8.21.0 ignores <c>-x foo://h:1</c> for a
/// <c>file://</c> URL (measured 2026-09-27, BL-338 Notes).
/// </remarks>
internal static class TransferProxySelection
{
    /// <summary>The one scheme that never uses a proxy.</summary>
    private const string FileScheme = "file";

    /// <summary>
    /// The failure for a <c>-U</c> user or password that percent-decodes to a NUL byte: exit 3 as curl sets the option, before
    /// the transfer begins. It is compared by reference, so that the runner ends the run at it, as curl does (BL-7502).
    /// </summary>
    internal static readonly TransferResult NulInProxyUserFailure =
        TransferResult.Failure(CurlExitCode.UrlMalformat, "URL using bad/illegal format or missing URL");

    /// <summary>The encoding whose bytes <c>-U</c> is percent-decoded in: the one credentials are sent in.</summary>
    private static readonly Encoding ProxyUserEncoding = CredentialEncoding.CommandLineText;

    /// <summary>
    /// The kind proxy text with no scheme names for each <see cref="ProxyType" />. <see cref="ProxyType.Https2" />
    /// is <c>-x</c>'s HTTP under <c>--proxy-http2</c> (ADR-0515), so it stays HTTP here and only asks the
    /// tunnel for HTTP/2 (<see cref="EngineComposition.CreateProxyTunnelOptions" />).
    /// </summary>
    private static readonly FrozenDictionary<ProxyType, ProxyKind> KindsWithoutScheme = new Dictionary<ProxyType, ProxyKind>
    {
        [ProxyType.Http] = ProxyKind.Http,
        [ProxyType.Http10] = ProxyKind.Http10,
        [ProxyType.Https] = ProxyKind.Https,
        [ProxyType.Https2] = ProxyKind.Http,
        [ProxyType.Socks4] = ProxyKind.Socks4,
        [ProxyType.Socks5] = ProxyKind.Socks5,
        [ProxyType.Socks4A] = ProxyKind.Socks4a,
        [ProxyType.Socks5Hostname] = ProxyKind.Socks5Hostname,
    }.ToFrozenDictionary();

    /// <summary>
    /// Chooses the proxy for <paramref name="url" />.
    /// </summary>
    /// <param name="selector">Reads <c>-x</c>, <c>--noproxy</c> and the proxy environment variables.</param>
    /// <param name="proxyOptions">The option group's proxy, pre-proxy, proxy type and no-proxy list.</param>
    /// <param name="throughUnixSocket">Whether <c>--unix-socket</c> or <c>--abstract-unix-socket</c> was given.</param>
    /// <param name="proxyUser">The <c>-U</c> or library proxy credential as given, or <see langword="null" />.</param>
    /// <param name="url">The URL being transferred.</param>
    /// <param name="proxy">
    /// The proxy, with <paramref name="proxyUser" />, percent-decoded when
    /// <paramref name="percentDecodesProxyUser" /> asks, when one was given and the proxy URL has
    /// none; <see langword="null" /> for a direct connection, a <c>file</c> URL, a transfer through a
    /// Unix domain socket or a failure.
    /// </param>
    /// <param name="failure">
    /// The selector's failure for proxy text curl cannot use, or exit 3 for a <c>-U</c> that decodes
    /// to a NUL byte, whatever the URL and proxy; <see langword="null" /> otherwise.
    /// </param>
    /// <param name="diagnosticLog">
    /// The run's diagnostic log, where the selector writes its choice under component <c>proxy</c>
    /// (BL-1072); <see langword="null" /> writes nothing.
    /// </param>
    /// <param name="percentDecodesProxyUser">
    /// <see langword="true" />, the default, for the curl tool's <c>-U</c>; <see langword="false" />
    /// for a library handle's <c>CURLOPT_PROXYUSERPWD</c>, <c>CURLOPT_PROXYUSERNAME</c> and
    /// <c>CURLOPT_PROXYPASSWORD</c>, which are sent as set (upstream test503).
    /// </param>
    /// <returns><see langword="true" /> unless the transfer must end with <paramref name="failure" />.</returns>
    internal static bool TrySelect(
        ProxySelector selector,
        EasyProxyOptions proxyOptions,
        bool throughUnixSocket,
        NetworkCredential? proxyUser,
        CurlUrl url,
        out ProxyEndpoint? proxy,
        [NotNullWhen(false)] out TransferResult? failure,
        IDiagnosticLog? diagnosticLog = null,
        bool percentDecodesProxyUser = true)
    {
        proxy = null;
        // curl 8.22.0 refuses a NUL in -U whatever the URL and proxy are (measured, BL-5883).
        if (!TryDecodeProxyUser(percentDecodesProxyUser, proxyUser, out NetworkCredential? decodedProxyUser, out failure))
        {
            return false;
        }

        // curl 8.21.0 drops the proxy, unread, when --unix-socket or --abstract-unix-socket is given
        // ("do not mix proxy and Unix domain sockets"; measured, BL-507).
        if (url.Scheme == FileScheme || throughUnixSocket)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(proxyOptions.PreProxy))
        {
            return TrySelectBehindPreProxy(selector, proxyOptions, proxyOptions.PreProxy, decodedProxyUser, url, diagnosticLog, out proxy, out failure);
        }

        if (!selector.TrySelect(url, proxyOptions.Proxy, KindWithoutSchemeOf(proxyOptions), proxyOptions.NoProxy, out ProxyEndpoint? selected, out failure, diagnosticLog, proxyOptions.ProxyPort))
        {
            return false;
        }

        proxy = WithProxyUser(WithHttp10Kind(selected, proxyOptions), decodedProxyUser);
        return true;
    }

    /// <summary>
    /// Refuses a <c>-U</c> user or password that decodes to a NUL byte as curl's tool sets the option, before it reads the
    /// URL (measured with curl 8.24.0, BL-7528).
    /// </summary>
    /// <param name="proxyUser">The <c>-U</c> user and password, not decoded, or <see langword="null" /> for none.</param>
    /// <returns><see cref="NulInProxyUserFailure" />, or <see langword="null" /> when they are accepted.</returns>
    internal static TransferResult? RefuseNulInProxyUser(NetworkCredential? proxyUser) =>
        TryDecodeProxyUser(percentDecodes: true, proxyUser, out _, out TransferResult? failure) ? null : failure;

    /// <summary>
    /// Percent-decodes the <c>-U</c> user and password, already split at the first colon, as the curl
    /// tool's are decoded: <c>%3A</c> is a colon in the user name, and a <c>%</c> without two hex
    /// digits after it stays as it is (measured on curl 8.22.0, BL-5883). Gives
    /// <paramref name="proxyUser" /> back as it is when <paramref name="percentDecodes" /> is
    /// <see langword="false" />.
    /// </summary>
    /// <returns><see langword="false" />, with exit 3, when either decodes to a NUL byte.</returns>
    private static bool TryDecodeProxyUser(
        bool percentDecodes,
        NetworkCredential? proxyUser,
        out NetworkCredential? decoded,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        decoded = proxyUser;
        failure = null;
        if (proxyUser is null || !percentDecodes)
        {
            return true;
        }

        string user = PercentDecoded(proxyUser.UserName);
        string password = PercentDecoded(proxyUser.Password);
        if (string.Concat(user, password).Contains('\0', StringComparison.Ordinal))
        {
            failure = NulInProxyUserFailure;
            return false;
        }

        decoded = new NetworkCredential(user, password);
        return true;
    }

    private static string PercentDecoded(string encoded) =>
        TransferCredentialLookup.DecodedUserInformation(encoded, ProxyUserEncoding) ?? string.Empty;

    /// <summary>
    /// Chooses the proxy when <c>--preproxy</c> names one, as curl 8.21.0 does (measured, BL-614):
    /// <c>--noproxy</c> matching the host drops both; the pre-proxy text is read first, with no scheme
    /// as SOCKS4, and an <c>http</c> or <c>https</c> one is exit 5 <c>Unsupported pre-proxy type for
    /// '&lt;text&gt;'</c>; with no <c>-x</c> (the environment is not read) the pre-proxy is the SOCKS
    /// proxy itself; a SOCKS <c>-x</c> is exit 5 <c>Having a SOCKS pre-proxy and proxy is not supported
    /// with '&lt;-x&gt;'</c>; an HTTP or HTTPS <c>-x</c> is the proxy, which the connector reaches
    /// through the pre-proxy (<c>EngineComposition.PreProxyOf</c>).
    /// </summary>
    private static bool TrySelectBehindPreProxy(
        ProxySelector selector,
        EasyProxyOptions options,
        string preProxyText,
        NetworkCredential? proxyUser,
        CurlUrl url,
        IDiagnosticLog? log,
        out ProxyEndpoint? proxy,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = null;
        if (!TrySelectPreProxy(selector, options, preProxyText, url, log, out ProxyEndpoint? preProxy, out failure)
            || preProxy is null
            || !TrySelectProxyBehindPreProxy(selector, options, url, log, out ProxyEndpoint? selected, out failure))
        {
            return failure is null;
        }

        proxy = WithProxyUser(WithHttp10Kind(selected, options) ?? preProxy, proxyUser);
        return true;
    }

    /// <summary>
    /// Reads the <c>--preproxy</c> text, with no scheme as SOCKS4: <see langword="null" /> when
    /// <c>--noproxy</c> matches the host, and exit 5 for an HTTP or HTTPS pre-proxy.
    /// </summary>
    private static bool TrySelectPreProxy(
        ProxySelector selector,
        EasyProxyOptions options,
        string preProxyText,
        CurlUrl url,
        IDiagnosticLog? log,
        out ProxyEndpoint? preProxy,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        if (!selector.TrySelect(url, preProxyText, ProxyKind.Socks4, options.NoProxy, out preProxy, out failure, log))
        {
            return false;
        }

        if (preProxy is not null && IsHttpKind(preProxy.Kind))
        {
            failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, $"Unsupported pre-proxy type for '{preProxyText}'");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Reads the <c>-x</c> or <c>--socks</c> proxy behind a pre-proxy: <see langword="null" /> when
    /// none was given or it is empty, and exit 5 for a SOCKS one.
    /// </summary>
    private static bool TrySelectProxyBehindPreProxy(
        ProxySelector selector,
        EasyProxyOptions options,
        CurlUrl url,
        IDiagnosticLog? log,
        out ProxyEndpoint? selected,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        selected = null;
        failure = null;
        if (options.Proxy is not { } proxyText)
        {
            return true;
        }

        if (!selector.TrySelect(url, proxyText, KindWithoutSchemeOf(options), options.NoProxy, out selected, out failure, log, options.ProxyPort))
        {
            return false;
        }

        if (selected is not null && !IsHttpKind(selected.Kind))
        {
            failure = TransferResult.Failure(
                CurlExitCode.CouldntResolveProxy,
                $"Having a SOCKS pre-proxy and proxy is not supported with '{proxyText}'");
            return false;
        }

        return true;
    }

    /// <summary>Whether <paramref name="kind" /> is an HTTP or HTTPS proxy, which a pre-proxy can lead to.</summary>
    private static bool IsHttpKind(ProxyKind kind) => kind is ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https;

    /// <summary>The kind proxy text with no scheme names: the option group's <see cref="EasyProxyOptions.ProxyType" />.</summary>
    private static ProxyKind KindWithoutSchemeOf(EasyProxyOptions options) => KindsWithoutScheme[options.ProxyType];

    /// <summary>
    /// Keeps <c>--proxy1.0</c>'s HTTP/1.0 for a proxy whose text names <c>http://</c>, as curl's
    /// <c>parse_proxy</c> leaves the proxy type as HTTP or HTTP/1.0 for that scheme (upstream test
    /// 213 sends <c>CONNECT … HTTP/1.0</c> for <c>--proxy1.0 http://A</c>, BL-1855).
    /// </summary>
    private static ProxyEndpoint? WithHttp10Kind(ProxyEndpoint? proxy, EasyProxyOptions options) =>
        proxy is { Kind: ProxyKind.Http } && options.ProxyType == ProxyType.Http10 ? proxy with { Kind = ProxyKind.Http10 } : proxy;

    /// <summary>
    /// Gives the proxy the <c>-U</c> credential when its URL carries no user information of its own,
    /// as curl's <c>parse_proxy</c> lets the URL's user and password win (CGR-079, BL-3608, ADR-0825).
    /// </summary>
    private static ProxyEndpoint? WithProxyUser(ProxyEndpoint? proxy, NetworkCredential? proxyUser) =>
        proxy is { Credential: null } && proxyUser is not null ? proxy with { Credential = proxyUser } : proxy;
}

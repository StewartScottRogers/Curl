using System.Diagnostics.CodeAnalysis;
using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Chooses the proxy curl 8.21.0 would use for a URL from <c>-x</c>/<c>--proxy</c> or a SOCKS
/// option such as <c>--socks5</c>, <c>--noproxy</c> and the proxy environment variables, which it reads through an injected
/// function so no test touches the real environment.
/// </summary>
/// <remarks>
/// <para>
/// A <c>file://</c> URL never uses a proxy. Otherwise the exemption list is
/// <c>--noproxy</c> when given, even empty, else <c>no_proxy</c>, else <c>NO_PROXY</c>; a
/// host it exempts (<see cref="NoProxyMatcher" />) is reached directly, whichever proxy was
/// named. Then the proxy is <c>-x</c> when given, else <c>&lt;scheme&gt;_proxy</c>, then
/// <c>&lt;SCHEME&gt;_PROXY</c> except for <c>http</c>, whose upper-case name curl never
/// reads; then for <c>ws</c> and the cleartext extension schemes <c>http_proxy</c>, for <c>wss</c>
/// and the extension schemes that always speak HTTPS <c>https_proxy</c> and
/// <c>HTTPS_PROXY</c> (<c>ProxyVariableNames</c> lists them); then <c>all_proxy</c>, then <c>ALL_PROXY</c>. Empty proxy text,
/// including <c>-x ""</c>, means a direct connection.
/// </para>
/// <para>
/// The lookups use exactly these names; how a name matches is the reader's business. On
/// Windows the process environment ignores case, so there <c>HTTP_PROXY</c> is read as
/// <c>http_proxy</c>, as the measured Schannel build does. An empty variable counts as
/// unset, as it does in that build. Measured against curl 8.21.0 on 2026-09-26 (ADR-0024).
/// </para>
/// </remarks>
/// <param name="readEnvironmentVariable">
/// Returns the value of the named environment variable, or <see langword="null" /> when it
/// is not set; production passes <see cref="Environment.GetEnvironmentVariable(string)" />.
/// </param>
public sealed class ProxySelector(Func<string, string?> readEnvironmentVariable)
{
    /// <summary>Whether to read a proxy name as Windows' curl does, whatever the locale; a test sets it.</summary>
    internal bool IsWindows { get; init; } = OperatingSystem.IsWindows();

    private readonly Func<string, string?> readEnvironmentVariable =
        readEnvironmentVariable ?? throw new ArgumentNullException(nameof(readEnvironmentVariable));

    /// <summary>Chooses the proxy for <paramref name="url" />, reading <c>-x</c> text with no scheme as HTTP.</summary>
    /// <param name="url">The URL being fetched.</param>
    /// <param name="proxyOption">The <c>-x</c>/<c>--proxy</c> text; <see langword="null" /> when not given.</param>
    /// <param name="noProxyOption">The <c>--noproxy</c> list; <see langword="null" /> when not given.</param>
    /// <param name="proxy">The proxy to use; <see langword="null" /> for a direct connection or a failure.</param>
    /// <param name="failure">
    /// The failure the transfer ends with when the chosen proxy text cannot be used
    /// (<see cref="ProxyUrlParser" />); <see langword="null" /> otherwise.
    /// </param>
    /// <returns><see langword="true" /> unless the chosen proxy text is unusable.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url" /> is <see langword="null" />.</exception>
    public bool TrySelect(
        CurlUrl url,
        string? proxyOption,
        string? noProxyOption,
        out ProxyEndpoint? proxy,
        [NotNullWhen(false)] out TransferResult? failure) =>
        TrySelect(url, proxyOption, ProxyKind.Http, noProxyOption, out proxy, out failure);

    /// <summary>
    /// Chooses the proxy for <paramref name="url" />, reading proxy option text with no scheme
    /// as a proxy of <paramref name="proxyOptionKind" />.
    /// </summary>
    /// <param name="url">The URL being fetched.</param>
    /// <param name="proxyOption">
    /// The text of the proxy option that won - <c>-x</c>/<c>--proxy</c>, <c>--socks4</c>,
    /// <c>--socks4a</c>, <c>--socks5</c> or <c>--socks5-hostname</c>; <see langword="null" />
    /// when none was given.
    /// </param>
    /// <param name="proxyOptionKind">
    /// The kind that option names: <see cref="ProxyKind.Http" /> for <c>-x</c>, the SOCKS kind
    /// for a SOCKS option. A scheme in the text wins over it, and it never applies to proxy
    /// text read from the environment.
    /// </param>
    /// <param name="noProxyOption">The <c>--noproxy</c> list; <see langword="null" /> when not given.</param>
    /// <param name="proxy">The proxy to use; <see langword="null" /> for a direct connection or a failure.</param>
    /// <param name="failure">
    /// The failure the transfer ends with when the chosen proxy text cannot be used
    /// (<see cref="ProxyUrlParser" />); <see langword="null" /> otherwise.
    /// </param>
    /// <param name="diagnosticLog">
    /// Where the choice is written, component <see cref="DiagnosticLogComponents.Proxy" />
    /// (BL-1072): the proxy chosen as <c>info</c>, by scheme, host and port only; a no-proxy
    /// match, naming its entry, and no proxy text as <c>verbose</c>. <see langword="null" />
    /// writes nothing.
    /// </param>
    /// <param name="portWhenTextGivesNone">
    /// <c>CURLOPT_PROXYPORT</c>: the port of a chosen proxy whose text names none; 0 keeps the
    /// kind's default port.
    /// </param>
    /// <returns><see langword="true" /> unless the chosen proxy text is unusable.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url" /> is <see langword="null" />.</exception>
    public bool TrySelect(
        CurlUrl url,
        string? proxyOption,
        ProxyKind proxyOptionKind,
        string? noProxyOption,
        out ProxyEndpoint? proxy,
        [NotNullWhen(false)] out TransferResult? failure,
        IDiagnosticLog? diagnosticLog = null,
        int portWhenTextGivesNone = 0)
    {
        ArgumentNullException.ThrowIfNull(url);

        ProxyDiagnosticLog log = new(diagnosticLog);
        proxy = null;
        failure = null;
        return IsReachedDirectly(url, noProxyOption, log)
            || TryParseProxyFor(url, proxyOption, proxyOptionKind, portWhenTextGivesNone, log, out proxy, out failure);
    }

    /// <summary>
    /// Returns the URL's host as curl compares it with an exemption list: an IPv6 address
    /// loses its brackets (<see cref="CurlUrl.Host" /> never carries the zone), and a name that is not ASCII is
    /// its punycode form (<see cref="CurlUrl.IdnHost" />), the form curl matches (BL-6551, STD-365).
    /// </summary>
    private static string HostName(CurlUrl url) => url.Host.StartsWith('[') ? url.Host[1..^1] : url.IdnHost;

    /// <summary>
    /// The host an exemption list is matched against: the URL's host, except for the cloud-storage schemes, whose
    /// URL names a bucket or account and whose connection goes to the endpoint host the scheme handler maps it to
    /// (the same rule as an oci hop, ADR-1290; BL-5480).
    /// </summary>
    private string EffectiveHost(CurlUrl url) => url.Scheme switch
    {
        "s3" => S3Host(HostName(url)),
        "gs" => GcsHost(),
        "az" => AzureBlobHost(HostName(url)),
        "abfs" or "abfss" => AccountHost(HostName(url), ".dfs.core.windows.net"),
        _ => HostName(url),
    };

    private string GcsHost()
    {
        string? emulator = Read("STORAGE_EMULATOR_HOST");
        string? text = emulator is not null && !emulator.Contains("://", StringComparison.Ordinal) ? "http://" + emulator : emulator;
        return EndpointHost(text) ?? "storage.googleapis.com";
    }

    private string S3Host(string bucket)
    {
        if (EndpointHost(Read("AWS_ENDPOINT_URL_S3") ?? Read("AWS_ENDPOINT_URL")) is { } endpoint)
        {
            return endpoint;
        }

        string awsHost = $"s3.{Read("AWS_REGION") ?? Read("AWS_DEFAULT_REGION") ?? "us-east-1"}.amazonaws.com";
        return bucket.Contains('.', StringComparison.Ordinal) ? awsHost : $"{bucket}.{awsHost}";
    }

    private static string AzureBlobHost(string host) =>
        System.Net.IPAddress.TryParse(host, out _) || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            ? host
            : AccountHost(host, ".blob.core.windows.net");

    private static string AccountHost(string host, string suffix) => host.Contains('.', StringComparison.Ordinal) ? host : host + suffix;

    private static string? EndpointHost(string? endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.IdnHost.Trim('[', ']')
            : null;

    /// <summary>Whether <paramref name="url" /> is a <c>file</c> URL or its host is exempt from every proxy.</summary>
    private bool IsReachedDirectly(CurlUrl url, string? noProxyOption, ProxyDiagnosticLog log)
    {
        if (url.Scheme == "file")
        {
            log.FileUrl();
            return true;
        }

        string host = EffectiveHost(url);
        if (NoProxyMatcher.MatchingEntry(host, noProxyOption ?? ReadNoProxy()) is not { } entry)
        {
            return false;
        }

        log.Exempted(host, entry);
        return true;
    }

    /// <summary>
    /// Parses the proxy text that applies to <paramref name="url" />: the option's when given,
    /// else the environment's; none or empty is a direct connection.
    /// </summary>
    private bool TryParseProxyFor(
        CurlUrl url,
        string? proxyOption,
        ProxyKind proxyOptionKind,
        int portWhenTextGivesNone,
        ProxyDiagnosticLog log,
        out ProxyEndpoint? proxy,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = null;
        failure = null;
        (string? proxyText, ProxyKind kindWithoutScheme) = proxyOption is null
            ? (ReadProxyFor(url.Scheme), ProxyKind.Http)
            : (proxyOption, proxyOptionKind);
        if (string.IsNullOrEmpty(proxyText))
        {
            log.NoneGiven(url);
            return true;
        }

        if (!ProxyUrlParser.TryParse(proxyText, kindWithoutScheme, out proxy, out failure, portWhenTextGivesNone))
        {
            return false;
        }

        if (IdnHostOf(proxy.Host) is not { } idnHost)
        {
            proxy = null;
            failure = TransferResult.Failure(CurlExitCode.UrlMalformat, UnconvertibleNameMessage);
            return false;
        }

        proxy = proxy.WithHost(idnHost);
        log.Chosen(url, proxy);
        return true;
    }

    /// <summary>curl's message for a proxy name IDNA cannot convert.</summary>
    private const string UnconvertibleNameMessage = "URL using bad/illegal format or missing URL";

    /// <summary>
    /// The proxy's <paramref name="host" /> in Punycode, which curl 8.24.0 resolves and names in its connect lines
    /// (BL-7406); <see langword="null" /> for a name it refuses: one that is not ASCII in a locale that keeps curl from
    /// converting it (BL-7387), or one IDNA cannot convert.
    /// </summary>
    private string? IdnHostOf(string host) =>
        !System.Text.Ascii.IsValid(host) && CurlUrl.LocaleRefusesUnicodeHostName(IsWindows, readEnvironmentVariable)
            ? null
            : CurlUrl.ToIdnHost(host);

    private string? ReadNoProxy() => Read("no_proxy") ?? Read("NO_PROXY");

    /// <summary>
    /// Finds the environment variable that gives the proxy for a URL of <paramref name="scheme" /> when
    /// no <c>-x</c> was given, which curl's <c>-v</c> names in <c>Uses proxy env variable</c> (BL-3740).
    /// </summary>
    /// <param name="scheme">The URL's scheme.</param>
    /// <param name="name">The name of the first non-empty variable curl reads, as spelt there.</param>
    /// <param name="value">That variable's value.</param>
    /// <returns><see langword="true" /> when a variable gives proxy text.</returns>
    public bool TryFindProxyVariable(string scheme, [NotNullWhen(true)] out string? name, [NotNullWhen(true)] out string? value)
    {
        foreach (string candidate in ProxyVariableNames(scheme))
        {
            if (Read(candidate) is { } found)
            {
                name = candidate;
                value = found;
                return true;
            }
        }

        name = null;
        value = null;
        return false;
    }

    private string? ReadProxyFor(string scheme) =>
        TryFindProxyVariable(scheme, out _, out string? proxyText) ? proxyText : null;

    private static readonly HashSet<string> HttpProxySchemes = ["ws", "mcp", "grpc", "socketio", "signalr", "mqtt5+ws"];

    private static readonly HashSet<string> HttpsProxySchemes = ["wss", "mcps", "grpcs", "socketios", "oci", "s3", "gs", "az", "abfs", "abfss", "signalrs", "webtransport"];

    /// <summary>
    /// The variables curl reads for <paramref name="scheme" />, in order: <c>&lt;scheme&gt;_proxy</c>, its upper
    /// case form (not for <c>http</c>), the HTTP proxy variable curl falls back to for a WebSocket URL
    /// (<c>http_proxy</c> for <c>ws</c> and the cleartext extension schemes <c>mcp</c>, <c>grpc</c>, <c>socketio</c> and <c>signalr</c>, <c>https_proxy</c> then <c>HTTPS_PROXY</c> for <c>wss</c> and for the extension schemes that always speak HTTPS: <c>mcps</c>, <c>grpcs</c>, <c>socketios</c>, <c>oci</c>, <c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>, <c>abfss</c>, <c>signalrs</c> and <c>webtransport</c>, ADR-1297), then
    /// <c>all_proxy</c> and <c>ALL_PROXY</c>.
    /// </summary>
    private static IEnumerable<string> ProxyVariableNames(string scheme)
    {
        string lowerName = scheme + "_proxy";
        yield return lowerName;
        if (scheme != "http")
        {
            yield return lowerName.ToUpperInvariant();
        }

        if (HttpProxySchemes.Contains(scheme))
        {
            yield return "http_proxy";
        }
        else if (HttpsProxySchemes.Contains(scheme))
        {
            yield return "https_proxy";
            yield return "HTTPS_PROXY";
        }

        yield return "all_proxy";
        yield return "ALL_PROXY";
    }

    private string? Read(string name)
    {
        string? value = readEnvironmentVariable(name);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}

using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that names what to connect to and the forward proxy to go through.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Builds the connect target for <paramref name="url" />: its host without IPv6
    /// brackets, its port, and TLS for <c>https</c>, and the host as typed for a certificate mismatch message (STD-346).
    /// </summary>
    private static ConnectTarget TargetOf(CurlUrl url) =>
        new(url.IdnHost, url.Port, url.Scheme == "https") { TlsDisplayHost = TypedHostWhenConverted(url) };

    // The host as typed, only for a name that was converted to its xn-- form: an address literal
    // (IPv6 in brackets) and a name the conversion left alone are named as they are.
    private static string? TypedHostWhenConverted(CurlUrl url) =>
        url.Host == url.IdnHost || url.Host.StartsWith('[') ? null : url.Host;

    /// <summary>
    /// Builds the connect target for <paramref name="plan" />: the forward proxy itself, marked
    /// <see cref="ConnectTarget.IsForwardProxy" />, with TLS for an HTTPS proxy; or else the URL's host, tunnelled through the transfer's proxy
    /// when it has one. Either is pooled under <c>https</c> for an <c>https</c> URL and
    /// <c>http</c> otherwise, so a forward proxy connection serves every origin behind it, and
    /// carries the transfer's events for the connector to report through (ADR-0050) and its
    /// diagnostic log for the connector's own lines (ADR-0222). Under <c>-f</c> it sets
    /// <see cref="ConnectTarget.FailsOnHttpErrorStatus" />, for the lines of a refused CONNECT.
    /// It names who the request acts as, so the pool never hands it a connection authenticated for another identity (ADR-1677).
    /// </summary>
    private static ConnectTarget TargetOf(HttpRequestPlan plan)
    {
        ConnectTarget urlTarget = TargetOf(plan.Context.Url);
        ConnectTarget target = plan.ForwardProxy is { } proxy
            ? new ConnectTarget(proxy.Host, proxy.Port, proxy.Kind == ProxyKind.Https) { IsForwardProxy = true, ForwardProxy = proxy, ApplicationProtocols = ForwardProxyApplicationProtocols(plan, proxy) }
            : WithKeptProxyLogin(urlTarget, plan) with
            {
                Proxy = plan.Options.ForwardProxy,
                SpeaksHttp = true,
                AltSvcRoute = RouteOfThisConnect(plan.Options.AltSvcRoute),
                ApplicationProtocols = plan.DowngradedToHttp11 ? Http11ApplicationProtocols : AltSvcApplicationProtocols.Of(plan.Options.AltSvcRoute),
            };
        return target with
        {
            PoolScheme = urlTarget.UseTls ? "https" : "http",
            Events = plan.Context.Events,
            DiagnosticLog = plan.Context.DiagnosticLog,
            FailsOnHttpErrorStatus = plan.Options.Fail == HttpFailMode.Fail,
            RequestIdentity = IdentityOf(plan),
            AllowsNegotiate = (plan.AuthRequest.AllowedSchemes & HttpAuthSchemes.Negotiate) != 0,
        };
    }

    // Gives a tunnelled target what an earlier transfer kept of its proxy login, for this transfer's own first URL: a hop
    // after a redirect carries none of it (BL-7609).
    private static ConnectTarget WithKeptProxyLogin(ConnectTarget target, HttpRequestPlan plan) =>
        plan.RedirectsFollowed != 0
            ? target
            : target with
            {
                ProxyAuthorizationKept = plan.Options.KeptProxyDigestAuthorization,
                ProxyChallengesKept = KeptTunnelChallengesOf(plan.Options),
                ProxyDigestStaysAvailable = plan.Options.ProxyDigestStaysAvailable,
            };

    // The challenges an earlier transfer kept, for the proxy that made them and no other (BL-7609).
    private static IReadOnlyList<string> KeptTunnelChallengesOf(HttpRequestOptions options) =>
        options.KeptProxyChallenges is { } kept && options.ForwardProxy is { } proxy
            && string.Equals(kept.Host, proxy.Host, StringComparison.OrdinalIgnoreCase) && kept.Port == proxy.Port
            ? kept.Challenges
            : [];

    // A copy for each target built: the connector writes curl's Alt-svc line once for each route object, so once for the
    // QUIC and TCP attempts of one connect and again for a later connect (BL-7393).
    private static AltSvcRoute? RouteOfThisConnect(AltSvcRoute? route) => route is null ? null : route with { };

    /// <summary>
    /// Gives what the handshake with a forward proxy offers through ALPN: <c>h2</c> then <c>http/1.1</c> to an
    /// HTTPS proxy under <c>--proxy-http2</c>, as curl 8.23.0 does for a forwarded request (BL-6217);
    /// <see langword="null" /> otherwise, which leaves the connector's <c>http/1.1</c> alone.
    /// </summary>
    private static IReadOnlyList<string>? ForwardProxyApplicationProtocols(HttpRequestPlan plan, ProxyEndpoint proxy) =>
        plan.Options.ProxyHttp2 && proxy.Kind == ProxyKind.Https && !plan.DowngradedToHttp11 ? H2ThenHttp11ApplicationProtocols : null;

    /// <summary>
    /// Gives the proxy the request is forwarded through in absolute form: an HTTP-kind proxy,
    /// for an <c>http</c> or <c>ftp</c> URL, without <c>-p</c>. Every other proxy is tunnelled through by
    /// the connector, and <see langword="null" /> is returned for it.
    /// </summary>
    private static ProxyEndpoint? ForwardProxyOf(CurlUrl url, HttpRequestOptions options) =>
        options.ForwardProxy is { Kind: ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https } proxy
            && !options.ProxyTunnel
            && !TargetOf(url).UseTls
            ? proxy
            : null;
}

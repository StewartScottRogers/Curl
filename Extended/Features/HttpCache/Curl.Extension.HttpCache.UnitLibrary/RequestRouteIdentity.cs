namespace Curl.Extension.HttpCache;

/// <summary>
/// What a request is sent as and through beyond its target URI, as key material for <see cref="CacheKey"/> (ADR-2002):
/// the request target when it is not the one the URI gives (<c>--request-target</c>, or dot segments kept by
/// <c>--path-as-is</c>), and the proxy with its credential and <c>--proxy-header</c> lines. An answer one of them got is
/// not served to a request without it.
/// </summary>
internal static class RequestRouteIdentity
{
    /// <summary>The material, one labelled line each; <see langword="null" /> when the request has none of them.</summary>
    /// <param name="context">The transfer, one <see cref="CacheableRequest.TargetUriOf"/> accepted.</param>
    public static string? MaterialOf(ITransferContext context)
    {
        string?[] material =
        [
            TargetMaterialOf(context),
            ProxyMaterialOf(context.Proxy),
            .. context.Http!.ProxyHeaders.Select(header => "proxy-header=" + header),
        ];
        var present = material.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    private static string? TargetMaterialOf(ITransferContext context)
    {
        if (context.Http!.RequestTarget is { } requestTarget)
        {
            return "request-target=" + requestTarget;
        }

        var sent = context.Url.AbsolutePath + (context.Url.Query is null ? string.Empty : "?" + context.Url.Query);
        var keyed = CacheableRequest.TargetUriOf(context)!.PathAndQuery;
        return sent == keyed ? null : "target=" + sent;
    }

    private static string? ProxyMaterialOf(ProxyEndpoint? proxy) =>
        proxy is null
            ? null
            : $"proxy={proxy.Kind} {proxy.Host} {proxy.Port} {proxy.UnixSocketPath}\nproxy-user={proxy.Credential?.UserName}:{proxy.Credential?.Password}";
}

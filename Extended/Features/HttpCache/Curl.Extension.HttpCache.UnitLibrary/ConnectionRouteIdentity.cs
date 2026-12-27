using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The option group's choice of the server a connection reaches, as key material for <see cref="CacheKey"/> (ADR-2002):
/// <c>--resolve</c>, <c>--connect-to</c>, <c>--preproxy</c>, <see cref="ExtensionConnectionOverrides.RoutingOptions"/>
/// (<c>--unix-socket</c>, <c>--doh-url</c> and the like) and <c>--npipe</c>.
/// </summary>
internal static class ConnectionRouteIdentity
{
    // Named rather than referenced, because an extension never references another (ADR-0999).
    private static readonly ExtensionOption NamedPipe = new("npipe", ExtensionOptionArgument.Value, string.Empty);

    /// <summary>The material, one labelled line each; <see langword="null" /> when the group chose none.</summary>
    /// <param name="values">The option group's extension options.</param>
    public static string? MaterialOf(ExtensionOptionValues values)
    {
        var overrides = values.ConnectionOverrides;
        string[] material =
        [
            .. overrides.ResolveEntries.Select(entry => "resolve=" + entry),
            .. overrides.ConnectToMappings.Select(mapping => "connect-to=" + mapping),
            .. overrides.PreProxy is { } preProxy ? ["preproxy=" + preProxy] : Array.Empty<string>(),
            .. overrides.RoutingOptions,
            .. values.ValueOf(NamedPipe) is { } pipe ? ["npipe=" + pipe] : Array.Empty<string>(),
        ];
        return material.Length == 0 ? null : string.Join('\n', material);
    }
}

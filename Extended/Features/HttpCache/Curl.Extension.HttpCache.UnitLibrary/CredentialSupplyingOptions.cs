using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The other extensions' options that make a request carry credentials their hooks add after the <c>--cache-dir</c> hook
/// has keyed it (EXT-147, ADR-1541): <c>--user-from-keychain</c>, the OAuth 2.0 flow options and <c>--privacy-pass</c>.
/// The cache cannot see those credentials, so it keys an entry on the options that choose them instead. They are named
/// here rather than referenced, because an extension never references another (ADR-0999).
/// </summary>
internal static class CredentialSupplyingOptions
{
    private static readonly ExtensionOption[] Options =
    [
        .. new[]
        {
            "user-from-keychain",
            "oauth2-client-credentials",
            "oauth2-device",
            "oauth2-pkce",
            "oauth2-client-id",
            "oauth2-client-secret",
            "oauth2-scope",
            "oauth2-device-url",
            "oauth2-authorize-url",
            "privacy-pass",
        }.Select(name => new ExtensionOption(name, ExtensionOptionArgument.Value, string.Empty)),
    ];

    /// <summary>
    /// The credential-supplying options the option group gave, one labelled line each, as credential material for
    /// <see cref="CacheKey"/>; <see langword="null" /> when it gave none of them.
    /// </summary>
    /// <param name="values">The option group's extension options.</param>
    public static string? MaterialOf(ExtensionOptionValues values)
    {
        var given = Options
            .Where(values.IsGiven)
            .Select(option => option.Name + "=" + values.ValueOf(option))
            .ToArray();
        return given.Length == 0 ? null : string.Join('\n', given);
    }
}

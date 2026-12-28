using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The other extensions' options that make a request carry credentials their hooks add: <c>--user-from-keychain</c>, the
/// OAuth 2.0 flow options and <c>--privacy-pass</c>. Those hooks run before the <c>--cache-dir</c> hook, which keys what
/// they add; the options that choose it are keyed as well (EXT-147, ADR-1541, ADR-2002). They are named here rather
/// than referenced, because an extension never references another (ADR-0999).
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
    /// The other extensions' options that make a request carry credentials their hooks add: <c>--user-from-keychain</c>, the
    /// OAuth 2.0 flow options and <c>--privacy-pass</c>. Those hooks run before the <c>--cache-dir</c> hook, which keys what
    /// they add; the options that choose it are keyed as well (EXT-147, ADR-1541, ADR-2002). They are named here rather
    /// than referenced, because an extension never references another (ADR-0999).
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

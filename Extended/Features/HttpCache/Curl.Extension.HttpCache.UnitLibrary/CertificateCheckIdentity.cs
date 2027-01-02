using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The other extensions' certificate checks the transfer asks for (EXT-357, ADR-2060): <c>--require-sct</c>,
/// <c>--mldsa-verify</c> and <c>--dane</c>. They judge the connection a response came over, and an answer from the cache opens
/// none, so a stored response answers only a request that asks for the same checks. They are named here rather than referenced,
/// because an extension never references another (ADR-0999).
/// </summary>
internal static class CertificateCheckIdentity
{
    private static readonly ExtensionOption[] Options =
    [
        new("require-sct", ExtensionOptionArgument.Value, string.Empty),
        new("mldsa-verify", ExtensionOptionArgument.None, string.Empty),
        new("dane", ExtensionOptionArgument.Value, string.Empty),
    ];

    /// <summary>
    /// The checks given, one labelled line each with its value, as key material for <see cref="CacheKey"/>;
    /// <see langword="null" /> without any, so such a request keys as it did before.
    /// </summary>
    /// <param name="values">The option group's extension options.</param>
    public static string? MaterialOf(ExtensionOptionValues values)
    {
        var given = Options
            .Where(values.IsGiven)
            .Select(option => "check." + option.Name + "=" + values.ValueOf(option))
            .ToArray();
        return given.Length == 0 ? null : string.Join('\n', given);
    }
}

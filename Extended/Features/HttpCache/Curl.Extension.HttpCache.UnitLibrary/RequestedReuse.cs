namespace Curl.Extension.HttpCache;

/// <summary>
/// Decides from a request's own cache directives (RFC 9111 §5.2.1) whether a stored response may answer it without
/// contacting the origin (ADR-1763).
/// </summary>
internal static class RequestedReuse
{
    /// <summary>
    /// The request's <c>Cache-Control</c> directives. A request with no <c>Cache-Control</c> field whose <c>Pragma</c>
    /// names <c>no-cache</c> has that directive (RFC 7234 §5.4).
    /// </summary>
    public static CacheControlDirectives DirectivesOf(IReadOnlyList<KeyValuePair<string, string>> requestHeaders) =>
        HttpHeaderValues.FindFirst(requestHeaders, "Cache-Control") is null && NamesNoCacheInPragma(requestHeaders)
            ? CacheControlDirectives.Parse([new("Cache-Control", "no-cache")])
            : CacheControlDirectives.Parse(requestHeaders);

    /// <summary>
    /// Whether <paramref name="stored"/> may answer the request: not under <c>no-cache</c> of either side, no older than
    /// <c>max-age</c>, fresh for at least <c>min-fresh</c> more, and fresh or no staler than <c>max-stale</c> accepts
    /// where the response permits stale use (§4.2.4).
    /// </summary>
    public static bool Allows(CacheControlDirectives asked, FreshnessCalculator freshness, StoredResponse stored)
    {
        var usability = freshness.Evaluate(stored);
        if (asked.Has("no-cache") || usability == CacheEntryUsability.MustValidate)
        {
            return false;
        }

        var age = freshness.CurrentAge(stored);
        var remaining = freshness.FreshnessLifetime(stored) - age;
        return !IsOlderThanAsked(asked, age)
            && !ExpiresSoonerThanAsked(asked, remaining)
            && (usability == CacheEntryUsability.Fresh || AcceptsStaleness(asked, -remaining));
    }

    private static bool NamesNoCacheInPragma(IReadOnlyList<KeyValuePair<string, string>> requestHeaders) =>
        (HttpHeaderValues.FindFirst(requestHeaders, "Pragma") ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries)
            .Contains("no-cache", StringComparer.OrdinalIgnoreCase);

    // max-age=0 refuses every age, so it always revalidates.
    private static bool IsOlderThanAsked(CacheControlDirectives asked, TimeSpan age) =>
        asked.TryGetDeltaSeconds("max-age", out var maxAge) && (maxAge == TimeSpan.Zero || age > maxAge);

    private static bool ExpiresSoonerThanAsked(CacheControlDirectives asked, TimeSpan remaining) =>
        asked.TryGetDeltaSeconds("min-fresh", out var minFresh) && remaining < minFresh;

    private static bool AcceptsStaleness(CacheControlDirectives asked, TimeSpan staleness) =>
        asked.HasWithoutValue("max-stale") || (asked.TryGetDeltaSeconds("max-stale", out var accepted) && staleness <= accepted);
}

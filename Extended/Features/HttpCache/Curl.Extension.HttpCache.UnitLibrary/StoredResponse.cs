using System.Globalization;

namespace Curl.Extension.HttpCache;

/// <summary>
/// One response as a cache stores it: its status line and status code, its header fields in
/// order, its body, and when the request that fetched it was sent and its response received
/// (the request_time and response_time of RFC 9111 §4.2.3).
/// </summary>
/// <param name="StatusLine">The status line without its line ending, such as <c>HTTP/1.1 200 OK</c>.</param>
/// <param name="StatusCode">The status code.</param>
/// <param name="Headers">The header fields, in the order they arrived.</param>
/// <param name="Body">The body bytes.</param>
/// <param name="RequestTime">When the request was sent.</param>
/// <param name="ResponseTime">When the response was received.</param>
public sealed record StoredResponse(
    string StatusLine,
    int StatusCode,
    IReadOnlyList<KeyValuePair<string, string>> Headers,
    byte[] Body,
    DateTimeOffset RequestTime,
    DateTimeOffset ResponseTime)
{
    /// <summary>The URL the download reported as <c>-w %{redirect_url}</c>, which a reuse reports again; <see langword="null" /> for none.</summary>
    public string? RedirectUrl { get; init; }

    /// <summary>
    /// This response with one <c>Age</c> field saying <paramref name="currentAge"/>, in place of any it arrived with,
    /// as a response reused without validation is sent (RFC 9111 §4, §5.1): whole seconds, from 0 to
    /// <see cref="DeltaSeconds.Greatest"/>.
    /// </summary>
    public StoredResponse WithAge(TimeSpan currentAge)
    {
        var seconds = Math.Clamp((long)currentAge.TotalSeconds, 0, DeltaSeconds.Greatest);
        return this with
        {
            Headers =
            [
                .. Headers.Where(field => !field.Key.Equals("Age", StringComparison.OrdinalIgnoreCase)),
                new("Age", seconds.ToString(CultureInfo.InvariantCulture)),
            ],
        };
    }
}

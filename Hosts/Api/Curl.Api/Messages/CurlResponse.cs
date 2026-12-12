using Curl.Api.Info;

namespace Curl.Api;

/// <summary>
/// What <see cref="CurlClient.SendAsync"/> received for one request: the final response's status,
/// reason and version, its headers and trailers as received, everything the transfer reported, and
/// the body. Immutable apart from reading <see cref="Body"/>.
/// </summary>
public sealed record CurlResponse
{
    /// <summary>The final response's status code (<c>CURLINFO_RESPONSE_CODE</c>); 0 when none was received.</summary>
    public int StatusCode { get; init; }

    /// <summary>The final status line's reason phrase; empty when it had none (HTTP/2 and HTTP/3 have none).</summary>
    public string ReasonPhrase { get; init; } = "";

    /// <summary>
    /// The HTTP version the response came over (<c>CURLINFO_HTTP_VERSION</c>);
    /// <see cref="System.Net.HttpVersion.Unknown"/> when no HTTP was spoken.
    /// </summary>
    public Version Version { get; init; } = System.Net.HttpVersion.Unknown;

    /// <summary>
    /// The final response's header fields, in the order received with their casing, duplicates
    /// included; the headers of an earlier response (a <c>1xx</c> or a followed redirect) are not here.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; } = [];

    /// <summary>
    /// The trailer fields received after the body, in the order received with their casing; complete
    /// once <see cref="Body"/> has been read to its end.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Trailers { get; init; } = [];

    /// <summary>
    /// What the transfer reported (<c>curl_easy_getinfo</c>) when <see cref="CurlClient.SendAsync"/>
    /// returned. <see cref="TransferInfo.HttpVersion"/> is final then (the response head names it, so it agrees with
    /// <see cref="Version"/>); every other value is final only when the transfer had already ended by then, so the
    /// byte counts, timings and the like are complete only once <see cref="Body"/> has been read to its end.
    /// </summary>
    public TransferInfo Info { get; init; } = new();

    /// <summary>
    /// What the extensions' transfer hooks gave the write-out of this transfer, each value by its variable name as
    /// <c>curl -w '%{name}'</c> prints it (ADR-1631): <c>--structured-fields</c> gives <c>structured_fields</c> and
    /// <c>structured_field.&lt;name&gt;</c>, and any other extension that offers write-out values appears here the same
    /// way. Names are matched ignoring case. Empty until the transfer ends, so it is complete once <see cref="Body"/> has
    /// been read to its end (<see cref="Info"/> holds the same values only when the transfer had ended by the time
    /// <see cref="CurlClient.SendAsync"/> returned).
    /// </summary>
    /// <example><code>CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, url) { ExtensionOptions = [new("structured-fields", null)] }, token);
    /// await response.Body.CopyToAsync(Stream.Null, token);
    /// string? cacheStatus = response.ExtensionResults.GetValueOrDefault("structured_field.cache-status");</code></example>
    public IReadOnlyDictionary<string, string> ExtensionResults { get; init; } = System.Collections.ObjectModel.ReadOnlyDictionary<string, string>.Empty;

    /// <summary>
    /// The response body, read asynchronously as the transfer delivers it (ADR-0635). Disposing it
    /// before its end aborts the transfer; a failure after the body started is thrown by its
    /// <c>ReadAsync</c> as a <see cref="Errors.CurlException"/>. <see cref="Stream.Null"/> by default.
    /// </summary>
    public Stream Body { get; init; } = Stream.Null;
}

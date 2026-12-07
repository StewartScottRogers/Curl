namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Adds the request headers of extension transfer hooks to <see cref="HttpRequestOptions" />, counting them apart from <c>-H</c>'s (ADR-1556).</summary>
internal static class HttpRequestOptionsExtensionHeaders
{
    /// <summary>Gives <paramref name="http" /> with <paramref name="headers" /> after its own, counted in <see cref="HttpRequestOptions.ExtensionHeaderCount" />.</summary>
    /// <param name="http">The options, whose headers stay first.</param>
    /// <param name="headers">The <c>Name: value</c> lines a hook adds.</param>
    /// <returns>The options with the headers added.</returns>
    internal static HttpRequestOptions WithExtensionHeaders(this HttpRequestOptions http, IEnumerable<string> headers)
    {
        string[] added = [.. headers];
        return http with { Headers = [.. http.Headers, .. added], ExtensionHeaderCount = http.ExtensionHeaderCount + added.Length };
    }
}

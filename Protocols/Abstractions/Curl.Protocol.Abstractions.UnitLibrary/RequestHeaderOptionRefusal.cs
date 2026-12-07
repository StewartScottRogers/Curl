namespace Curl.Protocol.Abstractions;

/// <summary>
/// Refuses <c>-H</c> for a cloud-storage scheme whose requests are built and signed from the URL alone, so a header a
/// script asks for is never silently dropped (EXT-156). Only the headers <c>-H</c> gave count: those an extension's
/// transfer hook added (<see cref="HttpRequestOptions.ExtensionHeaderCount" />) are left unsent without a refusal (ADR-1556).
/// </summary>
public static class RequestHeaderOptionRefusal
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for a custom request header its scheme cannot send, or
    /// <see langword="null"/> when it carries none.
    /// </summary>
    /// <param name="context">The transfer, whose <c>-H</c> headers are read.</param>
    /// <returns>The refusal's message, naming <c>-H</c>, or <see langword="null"/>.</returns>
    public static string? RefusalOf(ITransferContext context) =>
        context.Http is { } http && http.Headers.Count > http.ExtensionHeaderCount
            ? $"{context.Url.Scheme}:// does not support -H; it signs its own request headers and sends no custom ones"
            : null;
}

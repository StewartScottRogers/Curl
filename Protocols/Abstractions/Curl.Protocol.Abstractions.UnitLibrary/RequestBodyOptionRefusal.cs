namespace Curl.Protocol.Abstractions;

/// <summary>
/// Refuses the request-body options (<c>-d</c>, <c>--data-binary</c>, <c>-F</c>, <c>--json</c>) for a scheme whose
/// transfers upload only through <c>-T</c>, so a script's data is never silently dropped (ADR-1533).
/// </summary>
public static class RequestBodyOptionRefusal
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for a request body its scheme cannot send, or <see langword="null"/>
    /// when it carries none.
    /// </summary>
    /// <param name="context">The transfer, whose <c>-d</c>, <c>--json</c> and <c>-F</c> body is read.</param>
    /// <returns>The refusal's message, naming <c>-T</c>, or <see langword="null"/>.</returns>
    public static string? RefusalOf(ITransferContext context) =>
        context.PostData is not null || context.Http?.Body is not null
            ? $"{context.Url.Scheme}:// does not support -d, --data-binary, -F or --json; it sends no request body, use -T to upload"
            : null;
}

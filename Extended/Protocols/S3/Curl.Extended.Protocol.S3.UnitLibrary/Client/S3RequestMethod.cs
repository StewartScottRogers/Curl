using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Refuses the request methods an <c>s3://</c> transfer cannot send, and any request body from <c>-d</c>, <c>-F</c> or <c>--json</c> (ADR-1249, ADR-1533) any <c>-H</c> header (EXT-156) and any <c>-z</c>, <c>-b</c>, <c>-A</c> or <c>-e</c> (EXT-170): <c>-I</c>/<c>--head</c>, and a
/// <c>-X</c> other than <c>GET</c> without <c>-T</c> or <c>PUT</c> with it, so a <c>-X DELETE</c> never downloads instead.
/// </summary>
internal static class S3RequestMethod
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for a method the transfer cannot send, or <see langword="null"/> when
    /// it asks for none or for the one it sends.
    /// </summary>
    /// <param name="context">The transfer, whose <c>-I</c>, <c>-X</c> and <c>-T</c> are read.</param>
    /// <returns>The refusal's message, or <see langword="null"/>.</returns>
    internal static string? RefusalOf(ITransferContext context)
    {
        if (context.NoBody)
        {
            return $"{context.Url.Scheme}:// does not support -I/--head; it sends only GET, DELETE with -X DELETE, or PUT with -T";
        }

        return CustomMethodRefusalOf(context) ?? RequestBodyOptionRefusal.RefusalOf(context) ?? RequestHeaderOptionRefusal.RefusalOf(context) ?? UnsentRequestOptionRefusal.RefusalOf(context);
    }

    private static string? CustomMethodRefusalOf(ITransferContext context)
    {
        string[] sends = context.Upload is null ? ["GET", "DELETE"] : ["PUT"];
        return context.Http?.CustomMethod is { } method && !sends.Contains(method)
            ? $"{context.Url.Scheme}:// does not support -X {method}; it sends only GET, DELETE with -X DELETE, or PUT with -T"
            : null;
    }
}

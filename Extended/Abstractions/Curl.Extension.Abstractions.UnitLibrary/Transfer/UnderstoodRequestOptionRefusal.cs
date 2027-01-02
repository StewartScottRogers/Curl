using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>
/// Refuses, with exit 4 and before anything is connected, a request option the URL's scheme does not understand, so it
/// is never silently ignored (ADR-1557, ADR-1765, ADR-2006, ADR-2058).
/// </summary>
public static class UnderstoodRequestOptionRefusal
{
    private static readonly (RequestOptions Option, string Name, Func<ITransferContext, bool> IsGiven)[] Rules =
    [
        (RequestOptions.Form, "-F/--form", context => context.PostData is null && context.Http?.Body is not null),
        (RequestOptions.Data, "-d/--data or --json", context => context.PostData is not null),
        (RequestOptions.UploadFile, "-T/--upload-file", context => context.Upload is not null),
        (RequestOptions.Head, "-I/--head", context => context.NoBody),
        (RequestOptions.Method, "-X/--request", context => context.Http?.CustomMethod is not null),
        (RequestOptions.Header, "-H/--header", context => GivesAHeader(context.Http)),
        (RequestOptions.TimeCondition, "-z/--time-cond", context => context.TimeCondition is not null),
        (RequestOptions.Append, "-a/--append", context => context.Append && context.Upload is not null),
        (RequestOptions.Quote, "-Q/--quote", context => context.QuoteCommands.Count > 0),
        (RequestOptions.Cookie, "-b/--cookie", context => context.Http?.CookieStrings is not null),
        (RequestOptions.Credentials, "-u/--user, nor credentials from a netrc file or the URL", context => context.Credentials is not null),
        (RequestOptions.BearerToken, "--oauth2-bearer", context => context.Http?.BearerToken is not null),
    ];

    /// <summary>Refuses the first option the transfer carries that is not among <paramref name="understood" />.</summary>
    /// <param name="context">The transfer.</param>
    /// <param name="understood">The options the scheme understands.</param>
    /// <returns>The exit 4 result, or <see langword="null" /> when every option given is understood.</returns>
    public static TransferResult? RefusalOf(ITransferContext context, RequestOptions understood)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach ((RequestOptions option, string name, Func<ITransferContext, bool> isGiven) in Rules)
        {
            if (!understood.HasFlag(option) && isGiven(context))
            {
                return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support {name}");
            }
        }

        return null;
    }

    // Headers a hook added are not the user's, and --json's two lines only say what the data already is.
    private static bool GivesAHeader(HttpRequestOptions? http) =>
        http is not null
        && http.Headers.SkipLast(http.ExtensionHeaderCount).Any(header => header is not ("Content-Type: application/json" or "Accept: application/json"));
}

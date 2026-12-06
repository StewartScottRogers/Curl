namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// Lets a transfer hook give curl's handler an OAuth 2.0 access token it fetched, as <c>--oauth2-bearer</c> would, for the
/// extended protocols that read the bearer token from the transfer's options rather than from a request header.
/// </summary>
public static class TransferContextBearerToken
{
    /// <summary>Gives <paramref name="context" /> with <paramref name="token" /> as its <c>--oauth2-bearer</c> token.</summary>
    /// <param name="context">The transfer the hook was given.</param>
    /// <param name="token">The access token to send as a bearer token.</param>
    /// <returns>The same transfer with the bearer token set, replacing any <c>--oauth2-bearer</c> of its own.</returns>
    public static ITransferContext WithBearerToken(this ITransferContext context, string token)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(token);
        return new HookedTransferContext(
            context, context.Output, context.HeaderOutput, context.DumpHeaderOutput, (context.Http ?? new HttpRequestOptions()) with { BearerToken = token });
    }
}

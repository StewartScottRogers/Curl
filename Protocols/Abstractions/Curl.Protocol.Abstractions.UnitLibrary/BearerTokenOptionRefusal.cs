namespace Curl.Protocol.Abstractions;

/// <summary>
/// Refuses <c>--oauth2-bearer</c> for a scheme that signs or authenticates its requests with its own credentials and
/// has no way to send a bearer token, so the token is never silently dropped (EXT-170). Like the OAuth2 flows
/// (EXT-155) the refusal ends with exit 2, not the exit 4 of an unsendable request option.
/// </summary>
public static class BearerTokenOptionRefusal
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for a bearer token its scheme cannot send, or <see langword="null"/>
    /// when it carries none.
    /// </summary>
    /// <param name="context">The transfer, whose <c>--oauth2-bearer</c> token is read.</param>
    /// <returns>The refusal's message, naming <c>--oauth2-bearer</c>, or <see langword="null"/>.</returns>
    public static string? RefusalOf(ITransferContext context) =>
        context.Http?.BearerToken is not null
            ? $"{context.Url.Scheme}:// does not support --oauth2-bearer; it signs its own requests and sends no bearer token"
            : null;
}

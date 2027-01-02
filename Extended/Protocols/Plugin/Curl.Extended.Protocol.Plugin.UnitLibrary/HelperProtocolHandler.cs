using System.Text;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// Serves each scheme a <c>curl-proto-&lt;scheme&gt;</c> program was found for by running that program and talking
/// to it over its standard input and output (ADR-1142).
/// </summary>
/// <param name="programs">The helper programs' paths by lowercase scheme.</param>
/// <param name="starter">Starts a helper.</param>
public sealed class HelperProtocolHandler(IReadOnlyDictionary<string, string> programs, IHelperProcessStarter starter) : IAuthorizationRefusingProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Header | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = [.. programs.Keys];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if ((SslRequiredRefusal.RefusalOf(context, null) ?? OptionRefusal(context) ?? PartialTransferRefusal(context)) is { } refusal)
        {
            return refusal;
        }

        return await WholeResultTransfer.RunAsync(context, output => RunHelperAsync(context, output)).ConfigureAwait(false);
    }

    private async ValueTask<TransferResult> RunHelperAsync(ITransferContext context, Stream output)
    {
        string program = programs[context.Url.Scheme.ToLowerInvariant()];
        string helperName = Path.GetFileName(program);
        IHelperProcess helper;
        try
        {
            helper = starter.Start(program, WithoutPassword(context.Url));
        }
        catch (IOException failure)
        {
            return TransferResult.Failure(CurlExitCode.CouldntConnect, $"Failed to run {helperName}: {failure.Message}");
        }

        await using (helper.ConfigureAwait(false))
        {
            return await ExchangeAsync(new HelperExchange(helper, context, helperName, output)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gives the failure for a transfer whose proxy or <c>-u</c> credentials the helper would never see: the helper protocol
    /// has no channel for either, so running it would connect directly although a proxy is selected, or drop the credentials
    /// without a word (EXT-169, ADR-1552, EXT-199). Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 97 naming the proxy, exit 4 naming <c>-u</c>, or <see langword="null" />.</returns>
    private static TransferResult? OptionRefusal(ITransferContext context)
    {
        if (context.Proxy is { } proxy)
        {
            return TransferResult.Failure(CurlExitCode.Proxy, $"{context.Url.Scheme}:// cannot go through the proxy {proxy.Host}:{proxy.Port} (-x, ALL_PROXY): a curl-proto helper cannot be handed a proxy, so it would connect directly; give --noproxy to connect directly");
        }

        if (context.Credentials is { } credentials && !AreWrittenInUrl(credentials, context.Url))
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take credentials from -u, --netrc or --netrc-file: the curl-proto helper protocol has no channel for them");
        }

        return BearerRefusal(context);
    }

    /// <summary>
    /// Gives the exit 4 failure for <c>-r</c> or <c>-C</c>, which the helper protocol cannot ask for: a helper always
    /// gives or takes the whole resource, so a resumed download would append all of it to the partial file (EXT-293). A
    /// resume from offset 0 asks for all of it. Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 4 naming the option, or <see langword="null" />.</returns>
    private static TransferResult? PartialTransferRefusal(ITransferContext context)
    {
        bool ranged = context.RangeText is not null || context.Range is not null;
        if (!ranged && !context.ResumeUploadFromUnknownOffset && context.ResumeFrom.GetValueOrDefault() == 0)
        {
            return null;
        }

        string option = ranged ? "-r/--range" : "-C/--continue-at";
        return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support {option}; a curl-proto helper transfers only the whole resource");
    }

    // The helper reads the URL, so it sees only the credentials written there; -u or netrc may have given others
    // (EXT-262).
    private static bool AreWrittenInUrl(System.Net.NetworkCredential credentials, CurlUrl url) =>
        url.User is { } user && IsWritten(credentials.UserName, user) && IsWritten(credentials.Password, url.Password ?? string.Empty);

    // A non-ASCII percent escape is decoded with the platform's code page, which is not this library's to know, so such a
    // value counts as the one written.
    private static bool IsWritten(string sent, string written) =>
        string.Equals(Uri.UnescapeDataString(written), sent, StringComparison.Ordinal)
        || (written.Contains('%', StringComparison.Ordinal) && !Ascii.IsValid(sent));

    /// <summary>
    /// Gives the exit 4 failure for a <c>--oauth2-bearer</c> token, an <c>-H "Authorization: ..."</c> header (the first off the list, as Authorization is, ADR-1571), any other
    /// <c>-H</c> header off the known-safe list of ADR-1571 (which may carry a credential, as <c>X-Api-Key</c> does), or a
    /// <c>-b</c> cookie, none of which the helper protocol can carry (EXT-199, EXT-209). Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 4 naming the option or header, or <see langword="null" />.</returns>
    private static TransferResult? BearerRefusal(ITransferContext context)
    {
        string? option = context.Http is { } http ? UncarriableOption(http) : null;
        return option is null
            ? null
            : TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take {option}: a curl-proto helper cannot be handed {(option is "-b" ? "cookies" : "an authorization")}");
    }

    private static string? UncarriableOption(Curl.Protocol.Abstractions.HttpRequestOptions http)
    {
        if (http.BearerToken is not null)
        {
            return "--oauth2-bearer";
        }

        string? headerName = FirstUnsafeHeaderName(http.Headers);
        if (headerName is not null)
        {
            return headerName.Equals("DPoP", StringComparison.OrdinalIgnoreCase) ? "--dpop" : $"-H \"{headerName}: ...\"";
        }

        return http.CookieStrings is not null || http.HasCookieFiles ? "-b" : null;
    }
    /// <summary>The request header fields known to carry no credential (ADR-1571); every other field is refused.</summary>
    private static readonly string[] CredentialFreeHeaderNames =
        ["Accept", "Accept-Charset", "Accept-Encoding", "Accept-Language", "Cache-Control", "Pragma", "Connection", "Keep-Alive", "TE", "User-Agent", "Referer"];

    private static string? FirstUnsafeHeaderName(IReadOnlyList<string> headers)
    {
        foreach (string header in headers)
        {
            string name = header.Split(':', ';')[0].Trim();
            if (!CredentialFreeHeaderNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        return null;
    }
    /// <summary>
    /// Gives the URL as typed with its password taken out, for the helper's command line, where a process list shows it to
    /// other users (EXT-200, ADR-1597); the helper still reads the whole URL, password included, on its standard input.
    /// </summary>
    /// <param name="url">The transfer's URL.</param>
    /// <returns><c>scheme://user@host/...</c> for <c>scheme://user:password@host/...</c>; otherwise the URL as typed.</returns>
    internal static string WithoutPassword(CurlUrl url)
    {
        string typed = url.OriginalString;
        if (url.Password is null)
        {
            return typed;
        }

        // The scheme's colon is the first; curl splits the user information at its first '@' and the password at the
        // next colon, which sits in that user information because the URL has a password.
        int userStart = typed.IndexOf(':') + 1;
        int userInformationEnd = typed.IndexOf('@', userStart);
        int passwordColon = typed.IndexOf(':', userStart, userInformationEnd - userStart);
        return string.Concat(typed.AsSpan(0, passwordColon), typed.AsSpan(userInformationEnd));
    }

    private static async ValueTask<TransferResult> ExchangeAsync(HelperExchange exchange)
    {
        try
        {
            return await exchange.RunAsync().ConfigureAwait(false);
        }
        catch (HelperProtocolException failure)
        {
            return TransferResult.Failure(failure.ExitCode, ServerTextEscaping.EscapeControlCharacters(failure.Message), failure.BytesTransferred);
        }
        catch (IOException failure)
        {
            return TransferResult.Failure(CurlExitCode.RecvError, $"Failure talking to {exchange.HelperName}: {failure.Message}");
        }
    }
}

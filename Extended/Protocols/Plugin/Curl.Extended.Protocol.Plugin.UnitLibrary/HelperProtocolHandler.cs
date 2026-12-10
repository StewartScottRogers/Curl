using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// Serves each scheme a <c>curl-proto-&lt;scheme&gt;</c> program was found for by running that program and talking
/// to it over its standard input and output (ADR-1142).
/// </summary>
/// <param name="programs">The helper programs' paths by lowercase scheme.</param>
/// <param name="starter">Starts a helper.</param>
public sealed class HelperProtocolHandler(IReadOnlyDictionary<string, string> programs, IHelperProcessStarter starter) : IProtocolHandler
{
    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = [.. programs.Keys];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (OptionRefusal(context) is { } refusal)
        {
            return refusal;
        }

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
            return await ExchangeAsync(new HelperExchange(helper, context, helperName)).ConfigureAwait(false);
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

        if (context.Credentials is not null && context.Url.User is null)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take -u credentials: the curl-proto helper protocol has no channel for them");
        }

        return BearerRefusal(context);
    }

    /// <summary>
    /// Gives the exit 4 failure for a <c>--oauth2-bearer</c> token or an <c>-H "Authorization: ..."</c> header, which the
    /// helper protocol cannot carry either (EXT-199). Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 4 naming the option, or <see langword="null" />.</returns>
    private static TransferResult? BearerRefusal(ITransferContext context)
    {
        string? option = context.Http switch
        {
            { BearerToken: not null } => "--oauth2-bearer",
            { } http when http.Headers.Any(static header => header.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)) => "-H \"Authorization: ...\"",
            _ => null,
        };

        return option is null
            ? null
            : TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take {option}: a curl-proto helper cannot be handed an authorization");
    }

    /// <summary>
    /// Gives the URL as typed with its password taken out, for the helper's command line, where a process list shows it to
    /// other users (EXT-200, ADR-1594); the helper still reads the whole URL, password included, on its standard input.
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
            return TransferResult.Failure(failure.ExitCode, failure.Message, failure.BytesTransferred);
        }
        catch (IOException failure)
        {
            return TransferResult.Failure(CurlExitCode.RecvError, $"Failure talking to {exchange.HelperName}: {failure.Message}");
        }
    }
}

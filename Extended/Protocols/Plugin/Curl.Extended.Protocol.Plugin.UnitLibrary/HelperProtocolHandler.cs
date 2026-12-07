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
            helper = starter.Start(program, context.Url.OriginalString);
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
    /// without a word (EXT-169, ADR-1552). Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 97 naming the proxy, exit 4 naming <c>-u</c>, or <see langword="null" />.</returns>
    private static TransferResult? OptionRefusal(ITransferContext context)
    {
        if (context.Proxy is { } proxy)
        {
            return TransferResult.Failure(CurlExitCode.Proxy, $"{context.Url.Scheme}:// cannot go through the proxy {proxy.Host}:{proxy.Port} (-x, ALL_PROXY): a curl-proto helper cannot be handed a proxy, so it would connect directly; give --noproxy to connect directly");
        }

        return context.Credentials is not null && context.Url.User is null
            ? TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take -u credentials: a curl-proto helper cannot be handed them; put them in the URL if the helper reads them there")
            : null;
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

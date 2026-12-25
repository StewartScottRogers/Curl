using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Cache;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2.Options;

/// <summary>
/// Gets a token before the transfer, from the cache (refreshing it, RFC 6749 §6) or by the flow the options chose, and
/// sends it as <c>Authorization: Bearer</c> (RFC 6750 §2.1) after curl's own request headers (ADR-1075); with a key from
/// <see cref="TransferHookServices.DpopKeySource"/> (<c>--dpop</c>), gets a token bound to that key and sends it as
/// <c>Authorization: DPoP</c> (RFC 9449 §5, §7.1).
/// </summary>
/// <remarks>
/// A failed flow fails the transfer with the flow's exit code and message, and the transfer is never sent; so does a token
/// whose type is not the one asked for, <c>Bearer</c> or with a DPoP key <c>DPoP</c> (RFC 6749 §7.1, RFC 9449 §5), with
/// <see cref="CurlExitCode.WeirdServerReply"/>. This hook runs before <c>--dpop</c>'s, which therefore signs the request
/// carrying the token; a DPoP key that cannot be read is left to that hook to report, and no endpoint is asked. An HTTP
/// transfer that already carries a <c>DPoP</c> proof header (<c>-H</c>) fails with <see cref="CurlExitCode.FailedInit"/>
/// before any endpoint is asked: curl cannot give that proof the token's <c>ath</c> (RFC 9449 §4.2). A transfer whose
/// <c>-H</c> gives an <c>Authorization</c> header (even an empty one, which removes it) is sent as it is, asking no
/// endpoint: a header of the same name wins over a generated one, so one <c>Authorization</c> field is sent (RFC 9110 §11.6.2).
/// A handler that refuses every authorization (<see cref="IAuthorizationRefusingProtocolHandler"/>, the plugin protocol) fails with <see cref="CurlExitCode.NotBuiltIn"/> naming the flow option, before any endpoint is asked (EXT-208).
/// <c>az</c>, <c>abfs</c>, <c>abfss</c> and <c>gs</c> read their bearer token from <c>--oauth2-bearer</c> rather than a header, so the
/// token is given to them there (and <c>--dpop</c> with them fails with <see cref="CurlExitCode.FailedInit"/>); <c>s3</c> and <c>oci</c>
/// send no bearer token, so the flow fails with <see cref="CurlExitCode.FailedInit"/> before any endpoint is asked. The
/// endpoints are asked through the proxy curl's options choose for each endpoint's own URL (ADR-1621, ADR-1662); with a client
/// secret, a plain-<c>http</c> endpoint that would go through a proxy route that leaves the machine fails with
/// <see cref="CurlExitCode.FailedInit"/> before it is asked (ADR-1660).
/// </remarks>
/// <param name="configuration">What the options ask for, or <see langword="null"/> when they are wrong.</param>
/// <param name="optionError">What is wrong with the options, when <paramref name="configuration"/> is <see langword="null"/>.</param>
/// <param name="randomBytes">Gives cryptographically random octets.</param>
internal sealed class OAuth2TransferHook(OAuth2Configuration? configuration, string? optionError, Func<int, byte[]> randomBytes)
    : ITransferHook
{
    /// <summary>The failure when the host gives no connector.</summary>
    public const string NoServicesMessage = "The OAuth 2.0 options need curl's connector, which this transfer was not given.";

    /// <summary>The failure when the transfer carries a DPoP proof curl did not sign, which the flow's token cannot be bound to.</summary>
    public const string DpopProofMessage =
        "The --oauth2-* options cannot be combined with -H \"DPoP: ...\": curl cannot bind the flow's access token to a proof it did not sign. Use --dpop.";

    private const string DpopHeaderPrefix = "DPoP:";

    private string? firstHopAuthorization;

    /// <summary>Gets what the options ask for, or <see langword="null"/> when they are wrong.</summary>
    public OAuth2Configuration? Configuration => configuration;

    /// <inheritdoc/>
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        ValueTask.FromResult(TransferResult.Failure(CurlExitCode.FailedInit, NoServicesMessage));

    /// <inheritdoc/>
    public async ValueTask<TransferResult> ExecuteAsync(
        ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (configuration is null)
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, optionError!);
        }

        if (RefusalFor(context) is { } refusal)
        {
            return refusal;
        }

        if (SendsAuthorizationHeader(context))
        {
            return await next(context);
        }

        if (services.HandlerRefusesAuthorization)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// cannot take {FlowOptionName()}: a curl-proto helper cannot be handed an authorization");
        }

        return TryHopWithoutAsking(context, out var hop)
            ? await next(hop)
            : await AuthorizeWithDpopKeyIfAnyAsync(context, services, next);
    }

    /// <summary>Authorizes the transfer, binding the token to the <c>--dpop</c> key when the host gives a source for one; a key that cannot be read leaves the transfer as it is, for that hook to report.</summary>
    private async ValueTask<TransferResult> AuthorizeWithDpopKeyIfAnyAsync(
        ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (services.DpopKeySource is not { } source)
        {
            return await AuthorizeAsync(context, services, null, next);
        }

        return await source.ReadDpopKeyAsync(context.CancellationToken) is { } key
            ? await AuthorizeAsync(context, services, key, next)
            : await next(context);
    }

    /// <summary>Gives the failure for a transfer the flow cannot serve before any endpoint is asked, or <see langword="null"/> for one it can.</summary>
    private TransferResult? RefusalFor(ITransferContext context)
    {
        if (IgnoresTokens(context))
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, IgnoredTokenMessage(context));
        }

        return SendsDpopProof(context) ? TransferResult.Failure(CurlExitCode.FailedInit, DpopProofMessage) : null;
    }

    /// <summary>Tells whether the transfer's scheme sends no bearer token at all (<c>s3</c> signs with AWS keys, <c>oci</c> asks its own registry), so a token fetched for it would be thrown away.</summary>
    private static bool IgnoresTokens(ITransferContext context) =>
        context.Url.Scheme.Equals("s3", StringComparison.OrdinalIgnoreCase) || context.Url.Scheme.Equals("oci", StringComparison.OrdinalIgnoreCase);

    /// <summary>Tells whether the transfer's scheme takes its bearer token from <c>--oauth2-bearer</c>, not from a request header (<c>az</c>, <c>abfs</c>, <c>abfss</c>, <c>gs</c>).</summary>
    private static bool TakesBearerFromOptions(ITransferContext context) =>
        context.Url.Scheme.ToLowerInvariant() is "az" or "abfs" or "abfss" or "gs";

    private string FlowOptionName() => $"--{OAuth2Options.Flows.First(flow => flow.Kind == configuration!.Flow).Option.Name}";

    private string IgnoredTokenMessage(ITransferContext context) =>
        $"{FlowOptionName()} cannot be used with {context.Url.Scheme}://: that scheme sends no OAuth 2.0 bearer token.";

    private static bool SendsDpopProof(ITransferContext context) => context.Http is { } http && http.Headers.Any(IsDpopProof);

    /// <summary>
    /// Tells whether <c>-H</c> gives an <c>Authorization</c> header, even an empty one that removes it: a header of the same
    /// name wins over a generated one, as in curl, so no token is asked for or sent beside it.
    /// </summary>
    private static bool SendsAuthorizationHeader(ITransferContext context) =>
        context.Http is { } http
        && http.Headers.Any(header => header.Split([':', ';'], 2)[0].Trim().Equals("Authorization", StringComparison.OrdinalIgnoreCase));

    private static bool IsDpopProof(string header) =>
        header.StartsWith(DpopHeaderPrefix, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(header[DpopHeaderPrefix.Length..]);

    /// <summary>
    /// Gives the transfer for a followed hop without asking the token endpoint again: without the token when curl withholds its
    /// credentials there (another origin, no <c>--location-trusted</c>), with the first hop's token otherwise.
    /// </summary>
    private bool TryHopWithoutAsking(ITransferContext context, out ITransferContext hop)
    {
        hop = context;
        if (context.Http is not { RedirectsFollowed: > 0 } http)
        {
            return false;
        }

        if (!http.SendsCookieStrings)
        {
            return true;
        }

        if (Volatile.Read(ref firstHopAuthorization) is not { } kept)
        {
            return false;
        }

        hop = context.WithRequestHeaders([kept]);
        return true;
    }

    private async ValueTask<TransferResult> AuthorizeAsync(
        ITransferContext context, TransferHookServices services, IDpopKey? key, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (AuthorizationRefusalFor(context, services, key) is { } refusal)
        {
            return refusal;
        }

        var result = await GetTokenAsync(context, services, key);
        if (result.Token is not { } token)
        {
            return TransferResult.Failure(result.ExitCode, ServerTextEscaping.EscapeControlCharacters(result.Message!));
        }

        var scheme = key is null ? "Bearer" : "DPoP";
        if (!string.Equals(token.TokenType, scheme, StringComparison.OrdinalIgnoreCase))
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, WrongTokenTypeMessage(ServerTextEscaping.EscapeControlCharacters(token.TokenType), key));
        }

        return await next(WithToken(context, scheme, token.AccessToken));
    }

    /// <summary>Gives the failure for a token request that must not be made (a DPoP key for a scheme that sends only a Bearer token, or a client secret sent in plain <c>http</c> through a proxy), or <see langword="null"/> for one that may.</summary>
    private TransferResult? AuthorizationRefusalFor(ITransferContext context, TransferHookServices services, IDpopKey? key)
    {
        if (key is not null && TakesBearerFromOptions(context))
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, $"--dpop cannot be used with {context.Url.Scheme}://: that scheme sends only a Bearer token.");
        }

        return configuration!.ProxiedPlainHttpSecretRefusal(services.EndpointProxySelectorFor(context), context.NoProxy) is { } refusal
            ? TransferResult.Failure(CurlExitCode.FailedInit, refusal)
            : null;
    }

    /// <summary>Gives the transfer carrying the token: as <c>--oauth2-bearer</c> for the schemes that read it there, else as an <c>Authorization</c> header.</summary>
    private ITransferContext WithToken(ITransferContext context, string scheme, string accessToken)
    {
        if (TakesBearerFromOptions(context))
        {
            return context.WithBearerToken(accessToken);
        }

        var authorization = $"Authorization: {scheme} {accessToken}";
        Volatile.Write(ref firstHopAuthorization, authorization);
        return context.WithRequestHeaders([authorization]);
    }

    private async Task<OAuth2FlowResult> GetTokenAsync(ITransferContext context, TransferHookServices services, IDpopKey? key)
    {
        var request = configuration!.Request with { DpopKeyThumbprint = key?.Thumbprint };
        OAuth2HttpClient httpClient = new(services.Connector)
        {
            SelectProxy = services.EndpointProxySelectorFor(context),
            NoProxy = context.NoProxy,
            DpopProver = key is null ? null : new OAuth2DpopTokenProver(key, request.TokenEndpoint, context.TimeProvider),
        };
        var flow = configuration.FlowFor(httpClient, services, context.TimeProvider, services.StandardError, randomBytes);
        return configuration.CacheDirectory is { } directory
            ? await new OAuth2CachedTokenSource(new OAuth2TokenCache(new OAuth2TokenCacheFile(directory), httpClient, context.TimeProvider))
                .GetTokenAsync(request, flow, context.CancellationToken)
            : await flow.RunAsync(context.CancellationToken);
    }

    private static string WrongTokenTypeMessage(string tokenType, IDpopKey? key) =>
        key is null
            ? $"The token endpoint gave a token of type \"{tokenType}\", which curl cannot send."
            : $"The token endpoint gave a token of type \"{tokenType}\", not a DPoP token bound to the --dpop key.";
}

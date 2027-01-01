using System.Collections.Concurrent;
using System.Text.Json;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop;

/// <summary>
/// The <c>--dpop</c> transfer hook (ADR-1145). Every HTTP request carries a fresh DPoP proof in a <c>DPoP</c> header
/// (RFC 9449 §4.1), signed with the key read once from the key file. An <c>--oauth2-bearer</c> token, or the token of a
/// <c>Authorization: DPoP</c> header (<c>-H</c>'s, or an outer hook's for a token it fetched with this hook's key), is
/// bound to the proof by <c>ath</c>, and <c>--oauth2-bearer</c>'s is sent as <c>Authorization: DPoP</c> (§7.1) unless
/// such a header already sends a token, and not at all when <c>-H</c> gives any other <c>Authorization</c> header (or an
/// empty one), which wins as in curl so one field is sent (RFC 9110 §11.6.2). The last <c>DPoP-Nonce</c> each origin sent goes into its proofs, and a 400 or 401
/// answer that demands a new one with <c>use_dpop_nonce</c> is retried once with it (§8, §9, ADR-1832), its <c>-T</c> upload and its streamed request body
/// (<see cref="StreamBody" />) rewound first, and not retried when either cannot be rewound; the response is held until
/// then, so only the one kept is written. The hook runs inside every hook that sends several requests or changes a
/// request's method or URL (ADR-1426, ADR-1439), so each request is signed on its own; a scheme carried by HTTP
/// (<c>grpc</c>, <c>mcp</c>, <c>signalr</c>, <c>socketio</c>, <c>ws</c>, <c>mqtt5+ws</c>, <c>webtransport</c> and their TLS
/// forms) has a proof naming the method and URI of the handler's first HTTP request (§4.2, ADR-1832). A handler that makes further requests of its own, as the gRPC
/// (server reflection), MCP and SignalR ones do, signs each through the signer the hook puts on the transfer (ADR-1454): a proof naming
/// that request replaces the transfer's. A transfer that is not HTTP runs as it would without the hook, except that the cloud-storage schemes (<c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>, <c>abfss</c>, <c>oci</c>), which sign their own requests and send no custom header, fail with exit 2 naming <c>--dpop</c> (ADR-1556).
/// </summary>
/// <param name="keyFile">The PEM file of the private key.</param>
internal sealed class DpopTransferHook(string keyFile) : IDpopKeySource
{
    private const string AuthorizationPrefix = "Authorization: DPoP ";

    private static readonly HashSet<string> StorageSchemes = ["s3", "gs", "az", "abfs", "abfss", "oci"];

    private const string NonceError = "use_dpop_nonce";

    // The HTTP scheme that carries each scheme whose URL names another.
    private static readonly Dictionary<string, string> CarryingSchemes = new(StringComparer.Ordinal)
    {
        ["grpc"] = "http",
        ["grpcs"] = "https",
        ["mcp"] = "http",
        ["mcps"] = "https",
        ["mqtt5+ws"] = "http",
        ["signalr"] = "http",
        ["signalrs"] = "https",
        ["socketio"] = "http",
        ["socketios"] = "https",
        ["webtransport"] = "https",
        ["ws"] = "http",
        ["wss"] = "https",
    };

    // The method of the schemes whose handler sends it whatever the options say.
    private static readonly Dictionary<string, string> FixedMethods = new(StringComparer.Ordinal)
    {
        ["grpc"] = "POST",
        ["grpcs"] = "POST",
        ["mcp"] = "POST",
        ["mcps"] = "POST",
        ["mqtt5+ws"] = "GET",
        ["signalr"] = "POST",
        ["signalrs"] = "POST",
        ["socketio"] = "GET",
        ["socketios"] = "GET",
        ["webtransport"] = "CONNECT",
    };

    private readonly ConcurrentDictionary<string, string> _noncesByOrigin = new(StringComparer.Ordinal);
    private DpopKey? _key;

    public async ValueTask<IDpopKey?> ReadDpopKeyAsync(CancellationToken cancellationToken) =>
        await ReadKeyAsync(cancellationToken) is { } key ? new DpopPostProofKey(key) : null;

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.Http is null)
        {
            return await next(context);
        }

        var (key, failure) = await KeyOrFailureAsync(context);
        if (failure is not null)
        {
            return failure;
        }

        return await SendSignedAsync(key!, context, next);
    }

    /// <summary>Sends the transfer with a proof, once more with the server's new nonce when it asks and the bodies can be rewound.</summary>
    private async ValueTask<TransferResult> SendSignedAsync(DpopKey key, ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        var body = (context.Http!.Body as StreamBody)?.Content;
        var uploadStart = PositionOf(context.Upload);
        var bodyStart = PositionOf(body);
        var attempt = await AttemptAsync(key, context, next);
        if (attempt.AsksForNewNonce && TryRewind(context.Upload, uploadStart) && TryRewind(body, bodyStart))
        {
            attempt = await AttemptAsync(key, context, next);
        }

        await attempt.WriteToAsync(context);
        return attempt.Result;
    }

    /// <summary>
    /// Gives the <c>htu</c> of a URL: the scheme of the HTTP request that carries it, its host and port in lower case and
    /// that request's path, without query or fragment (RFC 9449 §4.2, §4.3). A <c>signalr</c> URL's first request is its
    /// <c>negotiate</c>, a <c>socketio</c> one's is for <c>/socket.io/</c> and an <c>mqtt5+ws</c> one's for <c>/mqtt</c>.
    /// </summary>
    internal static string TargetUriOf(CurlUrl url) => OriginOf(url) + PathOf(url);

    /// <summary>
    /// Gives the method of the request, as <c>htm</c> names it: the fixed one of a scheme whose handler chooses it
    /// (<c>POST</c> for gRPC, MCP and SignalR), <c>-X</c>'s or <c>GET</c> for a WebSocket upgrade, otherwise that of the
    /// request curl's options build.
    /// </summary>
    internal static string MethodOf(ITransferContext context)
    {
        var scheme = context.Url.Scheme.ToLowerInvariant();
        return FixedMethods.GetValueOrDefault(scheme)
            ?? (scheme is "ws" or "wss" ? UpgradeMethodOf(context) : OptionsMethodOf(context));
    }

    private static string UpgradeMethodOf(ITransferContext context) =>
        context.Http!.CustomMethod ?? (context.NoBody ? "HEAD" : "GET");

    private static string OptionsMethodOf(ITransferContext context) =>
        context.Http!.CustomMethod
        ?? (context.NoBody ? "HEAD"
        : SendsBody(context) ? "POST"
        : context.Upload is not null ? "PUT"
        : "GET");

    private static string PathOf(CurlUrl url) =>
        url.Scheme.ToLowerInvariant() switch
        {
            "signalr" or "signalrs" => url.AbsolutePath.TrimEnd('/') + "/negotiate",
            "socketio" or "socketios" => "/socket.io/",
            "mqtt5+ws" => "/mqtt",
            _ => url.AbsolutePath,
        };

    /// <summary>Tells whether the URL's scheme builds and signs its requests from the URL alone (the cloud-storage schemes), so a proof header could not be sent (ADR-1556).</summary>
    private static bool SignsItsOwnRequests(CurlUrl url) =>
        StorageSchemes.Contains(url.Scheme.ToLowerInvariant());

    /// <summary>Gives the key the proofs are signed with, or why the transfer cannot be signed: a scheme that signs its own requests, or a key file that cannot be read.</summary>
    private async ValueTask<(DpopKey? Key, TransferResult? Failure)> KeyOrFailureAsync(ITransferContext context)
    {
        if (SignsItsOwnRequests(context.Url))
        {
            return (null, TransferResult.Failure(CurlExitCode.FailedInit, $"--dpop cannot be used with {context.Url.Scheme}://: that scheme signs its own requests and sends no DPoP proof."));
        }

        return await ReadKeyAsync(context.CancellationToken) is { } key
            ? (key, null)
            : (null, TransferResult.Failure(CurlExitCode.ReadError, $"Failed to read a DPoP private key from {keyFile}"));
    }

    private static string HttpSchemeOf(CurlUrl url)
    {
        var scheme = url.Scheme.ToLowerInvariant();
        return CarryingSchemes.GetValueOrDefault(scheme, scheme);
    }

    /// <summary>
    /// Gives the access token the request sends: that of an <c>Authorization: DPoP ...</c> header, which curl sends in place
    /// of its own, else <c>--oauth2-bearer</c>'s.
    /// </summary>
    internal static string? AccessTokenOf(HttpRequestOptions http) => HeaderTokenOf(http) ?? (SendsAuthorizationHeader(http) ? null : http.BearerToken);

    private static long PositionOf(Stream? sent) => sent is { CanSeek: true } ? sent.Position : 0;

    /// <summary>Takes the upload or request body back to where the first try found it, so the retry sends it whole.</summary>
    /// <returns><see langword="false" /> when it cannot be taken back; the refusal then stands.</returns>
    private static bool TryRewind(Stream? sent, long start)
    {
        switch (sent)
        {
            case null:
                return true;
            case { CanSeek: false }:
                sent.Position = start;
                return true;
            case IUploadRewinder rewinder:
                return !rewinder.HasBeenRead || rewinder.RewindToStart() is null;
            default:
                return false;
        }
    }

    /// <summary>Tells whether <c>-H</c> gives an <c>Authorization</c> header, even an empty one that removes it: a header of the same name wins over <c>--oauth2-bearer</c>'s, as in curl.</summary>
    private static bool SendsAuthorizationHeader(HttpRequestOptions http) =>
        http.Headers.Any(header => header.Split([':', ';'], 2)[0].Trim().Equals("Authorization", StringComparison.OrdinalIgnoreCase));

    private static string? HeaderTokenOf(HttpRequestOptions http) =>
        http.Headers.Where(header => header.StartsWith(AuthorizationPrefix, StringComparison.OrdinalIgnoreCase)).Select(header => header[AuthorizationPrefix.Length..].Trim()).FirstOrDefault();

    private async ValueTask<DpopKey?> ReadKeyAsync(CancellationToken cancellationToken) =>
        _key ??= await DpopKeyFile.ReadAsync(keyFile, cancellationToken);

    private static bool SendsBody(ITransferContext context) =>
        context.PostData is not null || context.PostWithoutData || context.Http!.Body is not null;

    private async Task<DpopAttempt> AttemptAsync(DpopKey key, ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        var origin = OriginOf(context.Url);
        var nonce = _noncesByOrigin.GetValueOrDefault(origin);
        var proofHeader = ProofHeaderFor(key, context, MethodOf(context), context.Url, nonce);
        var attempt = new DpopAttempt(context.DumpHeaderOutput is not null);
        var signed = context.WithRequestHeaders(HeadersFor(proofHeader, context.Http!)).WithOutputs(attempt.Body, attempt.Head, attempt.DumpedHead);
        attempt.Result = await next(signed.WithRequestSigner(SignerReplacing(proofHeader, key, context)));
        if (NonceGivenBy(attempt.Result) is { } given)
        {
            _noncesByOrigin[origin] = given;
            attempt.AsksForNewNonce = given != nonce && DemandsNonce(attempt.Result.Report!, attempt.Body);
        }

        return attempt;
    }

    /// <summary>Gives the origin of the HTTP requests of a URL, under which the server's last nonce is kept, so a <c>signalr</c>
    /// URL and the <c>ws</c> one its handler asks next share it.</summary>
    private static string OriginOf(CurlUrl url)
    {
        var scheme = HttpSchemeOf(url);
        var isDefaultPort = url.IsDefaultPort || url.Port == (scheme == "https" ? 443 : 80);
        return scheme + "://" + url.Host.ToLowerInvariant() + (isDefaultPort ? string.Empty : ":" + url.Port);
    }

    /// <summary>Gives the <c>DPoP</c> header of a new proof, with its own <c>jti</c>, for one of the transfer's requests.</summary>
    private static string ProofHeaderFor(DpopKey key, ITransferContext context, string method, CurlUrl url, string? nonce) =>
        "DPoP: " + DpopProof.Create(key, new DpopRequest(DpopProof.NewId(), method, TargetUriOf(url), context.TimeProvider.GetUtcNow(), AccessTokenOf(context.Http!), nonce));

    /// <summary>
    /// Gives the signer of the transfer's further requests: it replaces the transfer's own proof header, and no other
    /// header, with a proof naming the further request, carrying the last nonce that request's origin sent.
    /// </summary>
    private RequestHeadersSigner SignerReplacing(string transferProofHeader, DpopKey key, ITransferContext context) =>
        (method, url, headers) =>
            [.. headers.Select(header => header == transferProofHeader ? ProofHeaderFor(key, context, method, url, _noncesByOrigin.GetValueOrDefault(OriginOf(url))) : header)];

    private static List<string> HeadersFor(string proofHeader, HttpRequestOptions http)
    {
        List<string> headers = [proofHeader];
        if (http.BearerToken is { } bearer && !SendsAuthorizationHeader(http))
        {
            headers.Add(AuthorizationPrefix + bearer);
        }

        return headers;
    }

    /// <summary>
    /// Tells whether the refusal demands a nonce: a 401 whose <c>WWW-Authenticate</c> names <c>use_dpop_nonce</c>, as a
    /// resource server's does (RFC 9449 §9), or a 400 whose JSON body does, as an authorization server's does (§8). A
    /// <c>DPoP-Nonce</c> header alone only supplies the nonce of the next request.
    /// </summary>
    private static bool DemandsNonce(TransferReport report, MemoryStream body) =>
        report.ResponseCode switch
        {
            401 => report.ResponseHeaders.Any(IsNonceChallenge),
            400 => NamesNonceError(body.ToArray()),
            _ => false,
        };

    private static bool IsNonceChallenge(KeyValuePair<string, string> field) =>
        field.Key.Equals("WWW-Authenticate", StringComparison.OrdinalIgnoreCase)
        && field.Value.Replace("\"", string.Empty, StringComparison.Ordinal).Contains("error=" + NonceError, StringComparison.Ordinal);

    private static bool NamesNonceError(byte[] body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                && error.ValueEquals(NonceError);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? NonceGivenBy(TransferResult result) =>
        result.Report?.ResponseHeaders.FirstOrDefault(field => field.Key.Equals("DPoP-Nonce", StringComparison.OrdinalIgnoreCase)).Value;
}

using System.Collections.Concurrent;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop;

/// <summary>
/// The <c>--dpop</c> transfer hook (ADR-1145). Every HTTP request carries a fresh DPoP proof in a <c>DPoP</c> header
/// (RFC 9449 §4.1), signed with the key read once from the key file. An <c>--oauth2-bearer</c> token, or the token of a
/// <c>Authorization: DPoP</c> header (<c>-H</c>'s, or an outer hook's for a token it fetched with this hook's key), is
/// bound to the proof by <c>ath</c>, and <c>--oauth2-bearer</c>'s is sent as <c>Authorization: DPoP</c> (§7.1) unless
/// such a header already sends a token, and not at all when <c>-H</c> gives any other <c>Authorization</c> header (or an
/// empty one), which wins as in curl so one field is sent (RFC 9110 §11.6.2). The last <c>DPoP-Nonce</c> each origin sent goes into its proofs, and a 400 or 401
/// answer that brings a new one is retried once with it (§8, §9), its <c>-T</c> upload and its streamed request body
/// (<see cref="StreamBody" />) rewound first, and not retried when either cannot be rewound; the response is held until
/// then, so only the one kept is written. The hook runs inside every hook that sends several requests or changes a
/// request's method or URL (ADR-1426, ADR-1439), so each request is signed on its own; a <c>grpc</c> or <c>grpcs</c>
/// call's proof names the HTTP <c>POST</c> that carries it. A handler that makes further requests of its own, as the gRPC
/// one does for server reflection, signs each through the signer the hook puts on the transfer (ADR-1454): a proof naming
/// that request replaces the transfer's. A transfer that is not HTTP runs as it would without the hook, except that the cloud-storage schemes (<c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>, <c>abfss</c>, <c>oci</c>), which sign their own requests and send no custom header, fail with exit 2 naming <c>--dpop</c> (ADR-1556).
/// </summary>
/// <param name="keyFile">The PEM file of the private key.</param>
internal sealed class DpopTransferHook(string keyFile) : IDpopKeySource
{
    private const string AuthorizationPrefix = "Authorization: DPoP ";

    private static readonly HashSet<string> StorageSchemes = ["s3", "gs", "az", "abfs", "abfss", "oci"];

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
    /// Gives the <c>htu</c> of a URL: the scheme of the HTTP request, its host and port in lower case and its path, without
    /// query or fragment (RFC 9449 §4.2, §4.3). A <c>grpc</c> URL's request goes over <c>http</c>, a <c>grpcs</c> one's
    /// over <c>https</c>.
    /// </summary>
    internal static string TargetUriOf(CurlUrl url) =>
        HttpSchemeOf(url) + "://" + url.Host.ToLowerInvariant() + (url.IsDefaultPort ? string.Empty : ":" + url.Port) + url.AbsolutePath;

    /// <summary>
    /// Gives the method of the request, as <c>htm</c> names it: <c>POST</c> for a gRPC call, whatever the options say,
    /// otherwise that of the request curl's options build.
    /// </summary>
    internal static string MethodOf(ITransferContext context) =>
        IsGrpc(context.Url) ? "POST" : OptionsMethodOf(context);

    private static string OptionsMethodOf(ITransferContext context) =>
        context.Http!.CustomMethod
        ?? (context.NoBody ? "HEAD"
        : SendsBody(context) ? "POST"
        : context.Upload is not null ? "PUT"
        : "GET");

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

    private static bool IsGrpc(CurlUrl url) => url.Scheme.ToLowerInvariant() is "grpc" or "grpcs";

    private static string HttpSchemeOf(CurlUrl url) =>
        url.Scheme.ToLowerInvariant() switch
        {
            "grpc" => "http",
            "grpcs" => "https",
            var scheme => scheme,
        };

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
            case { CanSeek: true }:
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
            attempt.AsksForNewNonce = given != nonce && attempt.Result.Report!.ResponseCode is 400 or 401;
        }

        return attempt;
    }

    private static string OriginOf(CurlUrl url) => url.Scheme.ToLowerInvariant() + "://" + url.Host.ToLowerInvariant() + ":" + url.Port;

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

    private static string? NonceGivenBy(TransferResult result) =>
        result.Report?.ResponseHeaders.FirstOrDefault(field => field.Key.Equals("DPoP-Nonce", StringComparison.OrdinalIgnoreCase)).Value;
}

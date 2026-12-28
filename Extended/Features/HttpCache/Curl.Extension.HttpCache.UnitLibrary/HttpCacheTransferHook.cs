using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The <c>--cache-dir</c> transfer hook (ADR-1069), a private cache (RFC 9111 §1). A cacheable GET whose
/// stored response the request's cache directives allow to be reused (<see cref="RequestedReuse"/>) is answered from the
/// directory without contacting the origin, with an <c>Age</c> field saying its current age (§4); under <c>only-if-cached</c> one with none is answered with a 504. Otherwise
/// the request goes out, conditional on the stored response's validators when there is one (§4.3.1); a 304
/// that selects it (§4.3.3) updates it (§4.3.4) and the stored response is written in the 304's place; after a 304
/// that does not, to a request with no condition of its own, the request goes again without one (ADR-1871); any
/// other response is written as received and stored when §3 allows, it has no <c>Vary</c> (§4.1) and its status is
/// not one <c>--retry</c> retries. A stored response written from the directory is held to <c>-f</c>,
/// <c>--fail-with-body</c> and <c>--max-filesize</c> (ADR-1740).
/// A cache that cannot be written leaves the transfer as it was.
/// </summary>
/// <param name="directory">Where the responses are stored.</param>
/// <param name="optionCredentialMaterial">The other extensions' credential-supplying options the option group gave (<see cref="CredentialSupplyingOptions"/>), keyed with each request's own credentials; <see langword="null" /> for none.</param>
internal sealed class HttpCacheTransferHook(CacheDirectory directory, string? optionCredentialMaterial) : ITransferHook
{
    private const int NotModified = 304;

    /// <summary>The statuses <c>--retry</c> retries. None is stored, so a retry reaches the origin (ADR-1740).</summary>
    private static readonly HashSet<int> RetriedStatuses = [408, 429, 500, 502, 503, 504, 522, 524];

    private static readonly ResponseStorability Storability = new(isSharedCache: false);

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (CacheableRequest.TargetUriOf(context) is not { } target)
        {
            return await RunInvalidatingAsync(context, next);
        }

        var key = CacheKey.For("GET", target, KeyMaterialOf(context));
        var requestHeaders = CacheableRequest.HeaderFieldsOf(context.Http!);
        var stored = UsableFor(context.Http!, await directory.ReadAsync(key, context.CancellationToken));
        var asked = RequestedReuse.DirectivesOf(requestHeaders);
        var freshness = new FreshnessCalculator(context.TimeProvider, isSharedCache: false);
        if (stored is not null && RequestedReuse.Allows(asked, freshness, stored))
        {
            return await AnswerFromCacheAsync(stored.WithAge(freshness.CurrentAge(stored)), context);
        }

        if (asked.Has("only-if-cached"))
        {
            return await AnswerFromCacheAsync(GatewayTimeout(context.TimeProvider.GetUtcNow()), context);
        }

        return await FetchAsync(new CacheLookup(key, requestHeaders, stored), context, next);
    }

    /// <summary>
    /// What the key holds besides the target URI: the request's credentials, how its body is decoded
    /// (<see cref="ContentDecodingIdentity"/>) and what it is sent as and through (<see cref="RequestRouteIdentity"/>);
    /// <see langword="null" /> for none.
    /// </summary>
    private string? KeyMaterialOf(ITransferContext context)
    {
        string?[] material =
        [
            CacheableRequest.CredentialMaterialOf(context, context.Http!, optionCredentialMaterial),
            ContentDecodingIdentity.MaterialOf(context.Http!),
            RequestRouteIdentity.MaterialOf(context),
        ];
        var present = material.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    /// <summary>
    /// Runs a transfer the cache does not answer. When it is an unsafe method (§4.4) that gets a non-error status,
    /// the stored responses for its target URI, and for a same-origin <c>Location</c> and <c>Content-Location</c>
    /// it names, are removed.
    /// </summary>
    private async ValueTask<TransferResult> RunInvalidatingAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        var result = await next(context);
        if (CacheableRequest.UnsafeTargetUriOf(context) is { } target && result.Report is { ResponseCode: >= 200 and < 400 } report)
        {
            TryInvalidate(target, report.ResponseHeaders);
        }

        return result;
    }

    private void TryInvalidate(Uri target, IReadOnlyList<KeyValuePair<string, string>> responseHeaders)
    {
        try
        {
            foreach (var uri in InvalidatedUris(target, responseHeaders))
            {
                directory.RemoveEntries(CacheKey.UriPrefix("GET", uri));
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // A cache that cannot be written leaves the transfer as it was.
        }
    }

    private static IEnumerable<Uri> InvalidatedUris(Uri target, IReadOnlyList<KeyValuePair<string, string>> responseHeaders)
    {
        yield return target;
        foreach (var field in new[] { "Location", "Content-Location" })
        {
            if (HttpHeaderValues.FindFirst(responseHeaders, field) is { } value
                && Uri.TryCreate(target, value, out var named)
                && IsSameOrigin(target, named))
            {
                yield return named;
            }
        }
    }

    private static bool IsSameOrigin(Uri target, Uri other) =>
        other.GetLeftPart(UriPartial.Authority) == target.GetLeftPart(UriPartial.Authority);

    /// <summary>
    /// The stored response the request may use: none when <c>-L</c> follows it, so the redirect is asked for again
    /// and followed (EXT-305).
    /// </summary>
    private static StoredResponse? UsableFor(HttpRequestOptions http, StoredResponse? stored) =>
        stored is not null && IsRedirectToFollow(http, stored.StatusCode, stored.Headers) ? null : stored;

    /// <summary>Whether <c>-L</c> follows the response; its body is discarded, so it is neither stored nor written from the cache.</summary>
    private static bool IsRedirectToFollow(HttpRequestOptions http, int statusCode, IReadOnlyList<KeyValuePair<string, string>> headers) =>
        http.FollowRedirects && statusCode is >= 300 and < 400 && HttpHeaderValues.FindFirst(headers, "Location") is not null;

    /// <summary>What <c>only-if-cached</c> gets when nothing stored may be reused (RFC 9111 §5.2.1.7).</summary>
    private static StoredResponse GatewayTimeout(DateTimeOffset now) =>
        new("HTTP/1.1 504 Gateway Timeout", 504, [new("Content-Length", "0")], [], now, now);

    private static async Task<TransferResult> AnswerFromCacheAsync(StoredResponse stored, ITransferContext context) =>
        Answered(stored, await StoredResponseOutput.WriteAsync(stored, context), context);

    private static TransferResult Answered(StoredResponse stored, (TransferResult Result, long HeadLength) written, ITransferContext context) =>
        written.Result with
        {
            Report = new TransferReport
            {
                ResponseCode = stored.StatusCode,
                ResponseHeaders = stored.Headers,
                DownloadSize = written.Result.BytesTransferred,
                HeaderSize = written.HeadLength,
                Method = "GET",
                EffectiveUrl = context.Url.OriginalString,
                ContentType = HttpHeaderValues.FindFirst(stored.Headers, "Content-Type"),
                RedirectUrl = stored.RedirectUrl,
            },
        };

    private static bool SelectsStored(CacheLookup lookup, TransferResult result) =>
        result is { IsSuccess: true, Report: { ResponseCode: NotModified } report }
        && CacheValidation.SelectsStoredResponse(lookup.Stored!, report.ResponseHeaders, HasOwnCondition(lookup.RequestHeaders));

    /// <summary>Whether the request carries a condition a 304 could be answering, apart from the ones the cache adds.</summary>
    private static bool HasOwnCondition(IReadOnlyList<KeyValuePair<string, string>> requestHeaders) =>
        HttpHeaderValues.FindFirst(requestHeaders, "If-None-Match") is not null
        || HttpHeaderValues.FindFirst(requestHeaders, "If-Modified-Since") is not null;

    private static bool IsStorable(IReadOnlyList<KeyValuePair<string, string>> requestHeaders, TransferResult result) =>
        result is { IsSuccess: true, Report: { } report }
        && !RetriedStatuses.Contains(report.ResponseCode)
        && HttpHeaderValues.FindFirst(report.ResponseHeaders, "Vary") is null
        && Storability.IsStorable("GET", report.ResponseCode, requestHeaders, report.ResponseHeaders);

    private async Task<TransferResult> FetchAsync(CacheLookup lookup, ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        var received = await ReceiveAsync(ConditionalOn(lookup.Stored, context), context, next);
        if (lookup.Stored is not null && SelectsStored(lookup, received.Result))
        {
            return await AnswerWithUpdatedAsync(lookup, received, context);
        }

        if (AnswersOnlyTheCachesCondition(lookup, received.Result))
        {
            received = await ReceiveAsync(context, context, next);
        }

        await StoredResponseOutput.WriteIfGivenAsync(context.HeaderOutput, received.Headers, context.CancellationToken);
        await StoredResponseOutput.WriteIfGivenAsync(context.DumpHeaderOutput, received.DumpedHeaders, context.CancellationToken);
        await context.Output.WriteAsync(received.Body, context.CancellationToken);
        if (IsStorable(lookup.RequestHeaders, received.Result) && !IsRedirectToFollow(context.Http!, received.Result.Report!.ResponseCode, received.Result.Report.ResponseHeaders))
        {
            await TryStoreAsync(lookup.Key, received.ToStoredResponse(), context.CancellationToken);
        }

        return received.Result;
    }

    /// <summary>Sends <paramref name="request"/>, capturing what it would write to <paramref name="context"/>'s outputs.</summary>
    private static async Task<ReceivedResponse> ReceiveAsync(ITransferContext request, ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        using MemoryStream body = new();
        using MemoryStream headers = new();
        using MemoryStream dumpedHeaders = new();
        var requestTime = context.TimeProvider.GetUtcNow();
        var result = await next(request.WithOutputs(body, headers, context.DumpHeaderOutput is null ? null : dumpedHeaders));
        return new ReceivedResponse(result, headers.ToArray(), dumpedHeaders.ToArray(), body.ToArray(), requestTime, context.TimeProvider.GetUtcNow());
    }

    /// <summary>
    /// Whether a 304 that does not select the stored response answers a condition the cache added and the request did
    /// not have. It may not be used (RFC 9111 §4.3.3), so the request goes again without the condition (ADR-1871).
    /// </summary>
    private static bool AnswersOnlyTheCachesCondition(CacheLookup lookup, TransferResult result) =>
        lookup.Stored is { } stored
        && IsNotModified(result)
        && !HasOwnCondition(lookup.RequestHeaders)
        && CacheValidation.BuildConditionalHeaders(stored).Any();

    private static bool IsNotModified(TransferResult result) => result is { IsSuccess: true, Report.ResponseCode: NotModified };

    private static ITransferContext ConditionalOn(StoredResponse? stored, ITransferContext context) =>
        stored is null
            ? context
            : context.WithRequestHeaders(CacheValidation.BuildConditionalHeaders(stored).Select(field => field.Key + ": " + field.Value));

    private async Task<TransferResult> AnswerWithUpdatedAsync(CacheLookup lookup, ReceivedResponse received, ITransferContext context)
    {
        var report = received.Result.Report!;
        var updated = CacheValidation.ApplyNotModified(lookup.Stored!, report.ResponseHeaders, received.RequestTime, received.ResponseTime);
        await TryStoreAsync(lookup.Key, updated, context.CancellationToken);
        var (written, headLength) = await StoredResponseOutput.WriteAsync(updated, context);
        var outcome = written.IsSuccess ? received.Result with { BytesTransferred = written.BytesTransferred } : written;
        return outcome with { Report = report with { RedirectUrl = report.RedirectUrl ?? updated.RedirectUrl, ResponseCode = updated.StatusCode, ResponseHeaders = updated.Headers, DownloadSize = written.BytesTransferred, HeaderSize = headLength } };
    }

    private async Task TryStoreAsync(string key, StoredResponse response, CancellationToken cancellationToken)
    {
        try
        {
            await directory.WriteAsync(key, response, cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // A cache that cannot be written leaves the transfer as it was.
        }
    }

    /// <summary>The request a cache lookup was for and what the directory held for it.</summary>
    private sealed record CacheLookup(string Key, IReadOnlyList<KeyValuePair<string, string>> RequestHeaders, StoredResponse? Stored);

    /// <summary>The response curl's handler received, captured to be written on and perhaps stored.</summary>
    private sealed record ReceivedResponse(TransferResult Result, byte[] Headers, byte[] DumpedHeaders, byte[] Body, DateTimeOffset RequestTime, DateTimeOffset ResponseTime)
    {
        public StoredResponse ToStoredResponse() => new(
            StoredResponseOutput.StatusLineIn(Headers, Result.Report!.ResponseCode),
            Result.Report.ResponseCode,
            Result.Report.ResponseHeaders,
            Body,
            RequestTime,
            ResponseTime)
        {
            RedirectUrl = Result.Report.RedirectUrl,
        };
    }
}

using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The <c>--cache-dir</c> transfer hook (ADR-1069), a private cache (RFC 9111 §1). A cacheable GET whose
/// stored response is fresh (§4.2), and no older than the request's <c>max-age</c> (§5.2.1.1), is answered from the directory without contacting the origin. Otherwise
/// the request goes out, conditional on the stored response's validators when there is one (§4.3.1); a 304
/// that selects it (§4.3.3) updates it (§4.3.4) and the stored response is written in the 304's place; any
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
        var stored = await directory.ReadAsync(key, context.CancellationToken);
        if (stored is not null && IsFreshFor(stored, requestHeaders, context.TimeProvider))
        {
            return Answered(stored, await StoredResponseOutput.WriteAsync(stored, context), context);
        }

        return await FetchAsync(new CacheLookup(key, requestHeaders, stored), context, next);
    }

    /// <summary>
    /// What the key holds besides the target URI: the request's credentials and how its body is decoded
    /// (<see cref="ContentDecodingIdentity"/>); <see langword="null" /> for neither.
    /// </summary>
    private string? KeyMaterialOf(ITransferContext context)
    {
        string?[] material =
        [
            CacheableRequest.CredentialMaterialOf(context, context.Http!, optionCredentialMaterial),
            ContentDecodingIdentity.MaterialOf(context.Http!),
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
        catch (IOException)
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

    private static bool IsFreshFor(StoredResponse stored, IReadOnlyList<KeyValuePair<string, string>> requestHeaders, TimeProvider timeProvider)
    {
        var directives = CacheControlDirectives.Parse(requestHeaders);
        var freshness = new FreshnessCalculator(timeProvider, isSharedCache: false);
        return !directives.Has("no-cache")
            && freshness.Evaluate(stored) == CacheEntryUsability.Fresh
            && !IsOlderThanAsked(directives, freshness, stored);
    }

    /// <summary>
    /// Whether the request's <c>max-age</c> refuses the stored response's age (RFC 9111 §5.2.1.1); <c>max-age=0</c>
    /// refuses every age, so it always revalidates.
    /// </summary>
    private static bool IsOlderThanAsked(CacheControlDirectives directives, FreshnessCalculator freshness, StoredResponse stored) =>
        directives.TryGetDeltaSeconds("max-age", out var maxAge)
        && (maxAge == TimeSpan.Zero || freshness.CurrentAge(stored) > maxAge);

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
        using MemoryStream body = new();
        using MemoryStream headers = new();
        using MemoryStream dumpedHeaders = new();
        var requestTime = context.TimeProvider.GetUtcNow();
        var result = await next(ConditionalOn(lookup.Stored, context).WithOutputs(body, headers, context.DumpHeaderOutput is null ? null : dumpedHeaders));
        var received = new ReceivedResponse(result, headers.ToArray(), body.ToArray(), requestTime, context.TimeProvider.GetUtcNow());
        if (lookup.Stored is not null && SelectsStored(lookup, result))
        {
            return await AnswerWithUpdatedAsync(lookup, received, context);
        }

        await StoredResponseOutput.WriteIfGivenAsync(context.HeaderOutput, received.Headers, context.CancellationToken);
        await StoredResponseOutput.WriteIfGivenAsync(context.DumpHeaderOutput, dumpedHeaders.ToArray(), context.CancellationToken);
        await context.Output.WriteAsync(received.Body, context.CancellationToken);
        if (IsStorable(lookup.RequestHeaders, result))
        {
            await TryStoreAsync(lookup.Key, received.ToStoredResponse(), context.CancellationToken);
        }

        return result;
    }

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
        return outcome with { Report = report with { ResponseCode = updated.StatusCode, ResponseHeaders = updated.Headers, DownloadSize = written.BytesTransferred, HeaderSize = headLength } };
    }

    private async Task TryStoreAsync(string key, StoredResponse response, CancellationToken cancellationToken)
    {
        try
        {
            await directory.WriteAsync(key, response, cancellationToken);
        }
        catch (IOException)
        {
            // A cache that cannot be written leaves the transfer as it was.
        }
    }

    /// <summary>The request a cache lookup was for and what the directory held for it.</summary>
    private sealed record CacheLookup(string Key, IReadOnlyList<KeyValuePair<string, string>> RequestHeaders, StoredResponse? Stored);

    /// <summary>The response curl's handler received, captured to be written on and perhaps stored.</summary>
    private sealed record ReceivedResponse(TransferResult Result, byte[] Headers, byte[] Body, DateTimeOffset RequestTime, DateTimeOffset ResponseTime)
    {
        public StoredResponse ToStoredResponse() => new(
            StoredResponseOutput.StatusLineIn(Headers, Result.Report!.ResponseCode),
            Result.Report.ResponseCode,
            Result.Report.ResponseHeaders,
            Body,
            RequestTime,
            ResponseTime);
    }
}

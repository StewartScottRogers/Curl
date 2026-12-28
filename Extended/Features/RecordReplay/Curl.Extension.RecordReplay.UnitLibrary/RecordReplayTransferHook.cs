using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.RecordReplay;

/// <summary>
/// The <c>--record</c> and <c>--replay</c> transfer hook (ADR-1135). An HTTP transfer whose request has an exchange in
/// the replay directory is answered from it without contacting the server (section 5); one that has none fails with
/// exit 7 unless a record directory is given too, when it goes out. A transfer that goes out with a record directory
/// is written on as received and, when a response arrived, recorded (section 4). A transfer that is not HTTP runs
/// as it would without the hook.
/// </summary>
/// <param name="replay">Where exchanges are answered from, or <see langword="null" /> without <c>--replay</c>.</param>
/// <param name="record">Where exchanges are recorded to, or <see langword="null" /> without <c>--record</c>.</param>
internal sealed class RecordReplayTransferHook(ExchangeDirectory? replay, ExchangeDirectory? record) : ITransferHook
{
    /// <summary>What a recorded URL puts in place of a user and password (ADR-1134 uses the same text for <c>url.full</c>).</summary>
    internal const string RedactedUserInfo = "REDACTED:REDACTED";

    private static readonly Regex CodingFieldLine = new(@"^Content-(Encoding|Length):[^\n]*\n", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Puts <see cref="RedactedUserInfo" /> in place of any user information in <paramref name="url" />.</summary>
    /// <param name="url">The URL as given.</param>
    /// <returns>The URL with no credentials; a URL with no user information is returned unchanged.</returns>
    internal static string Redacted(string url)
    {
        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
        var firstDelimiter = url.IndexOfAny(['/', '?', '#']);
        var authorityStart = schemeEnd >= 0 && (firstDelimiter < 0 || schemeEnd < firstDelimiter) ? schemeEnd + 3 : 0;
        var authorityEnd = url.IndexOfAny(['/', '?', '#'], authorityStart);
        var authority = authorityEnd < 0 ? url[authorityStart..] : url[authorityStart..authorityEnd];
        var at = authority.LastIndexOf('@');
        return at < 0 ? url : url[..authorityStart] + RedactedUserInfo + url[(authorityStart + at)..];
    }

    private static readonly Regex UrlFieldLine = new(@"^[^\r\n:]+:[^\r\n]*", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex UserInfo = new(@"(?<=//)[^/?#\s<>""]*@", RegexOptions.CultureInvariant);

    /// <summary>Puts <see cref="RedactedUserInfo" /> in place of the user information of every URL in every header line of <paramref name="head" />.</summary>
    /// <param name="head">The head bytes as received.</param>
    /// <returns>The head with no credentials in those lines; a head with none is returned unchanged.</returns>
    internal static byte[] RedactedHead(byte[] head)
    {
        var text = Encoding.Latin1.GetString(head);
        var redacted = UrlFieldLine.Replace(text, line => UserInfo.Replace(line.Value, RedactedUserInfo + "@"));
        return redacted == text ? head : Encoding.Latin1.GetBytes(redacted);
    }

    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        RunAsync(context, null, next);

    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        RunAsync(context, services.ContentDecoding, next);

    private async ValueTask<TransferResult> RunAsync(ITransferContext context, RecordedContentDecoding? decoding, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.Http is null)
        {
            return await next(context);
        }

        var method = ExchangeKey.MethodOf(context);
        var url = Redacted(context.Url.OriginalString);
        context = await ReadableAgainAsync(context);
        var body = context.PostData ?? ReadOnlyMemory<byte>.Empty;
        var key = await ExchangeKey.ForAsync(method, url, body, ExchangeKey.RangeOf(context), context.Upload, context.CancellationToken);
        if (replay is not null)
        {
            if (await replay.ReadAsync(key, context.CancellationToken) is { } exchange)
            {
                return await ReplayAsync(WithUnredactedUrl(exchange, url), context, decoding);
            }

            if (record is null)
            {
                return TransferResult.Failure(CurlExitCode.CouldntConnect, $"No recorded exchange for {method} {CredentialQueryRedactor.Redacted(url)} in {replay.Path}");
            }
        }

        return await RecordAsync(record!, new RecordedExchange(method, url, 0, [], []), key, context, next);
    }

    // The file holds the URL with its credential values redacted; a replay reports the URL the transfer was given.
    private static RecordedExchange WithUnredactedUrl(RecordedExchange exchange, string url) =>
        exchange.Url == CredentialQueryRedactor.Redacted(url) ? exchange with { Url = url } : exchange;

    private static async Task<TransferResult> ReplayAsync(RecordedExchange exchange, ITransferContext context, RecordedContentDecoding? decoding)
    {
        var headers = RecordedHead.FieldsOfLastResponse(exchange.Head);
        if (IsPartOfAResponse(exchange, headers, context))
        {
            return TransferResult.Failure(CurlExitCode.PartialFile, $"The recorded exchange for {exchange.Method} {CredentialQueryRedactor.Redacted(exchange.Url)} holds only part of the response");
        }

        var failMode = exchange.StatusCode >= 400 ? context.Http!.Fail : HttpFailMode.None;
        BodyWritten written = new(exchange.Body.Length, null, null);
        if (failMode != HttpFailMode.Fail)
        {
            // HeaderOutput already is the -D stream, or a tee of it and -i's: the head goes there once (ADR-1135).
            await WriteIfGivenAsync(context.HeaderOutput, exchange.Head, context.CancellationToken);
            written = await WriteBodyAsync(exchange, headers, context, decoding);
        }
        else
        {
            // Under -f the head is for -D alone, not for -i.
            await WriteIfGivenAsync(context.DumpHeaderOutput, exchange.Head, context.CancellationToken);
        }

        var outcome = written.Failure ?? OutcomeOf(exchange, failMode, written.Delivered ?? written.Downloaded);
        return outcome with
        {
            Report = new TransferReport
            {
                ResponseCode = exchange.StatusCode,
                ResponseHeaders = headers,
                DownloadSize = written.Downloaded,
                DeliveredSize = written.Delivered,
                HeaderSize = exchange.Head.Length,
                Method = exchange.Method,
                EffectiveUrl = exchange.Url,
                ContentType = ValueOf(headers, "Content-Type"),
                RedirectUrl = RedirectTarget(exchange, headers),
            },
        };
    }

    // The bytes of the recorded body that went to the output, decoded under --compressed as a live transfer decodes them.
    private static async Task<BodyWritten> WriteBodyAsync(RecordedExchange exchange, IReadOnlyList<KeyValuePair<string, string>> headers, ITransferContext context, RecordedContentDecoding? decoding)
    {
        if (ExceedsMaxFileSize(exchange, context))
        {
            return new(0, null, TransferResult.Failure(CurlExitCode.FilesizeExceeded, WholeResultTransfer.MaxFileSizeExceeded));
        }

        if (decoding is null || !IsDecoded(context.Http!, headers))
        {
            await context.Output.WriteAsync(exchange.Body, context.CancellationToken);
            return new(exchange.Body.Length, null, null);
        }

        return await DecodeBodyAsync(exchange, headers, context, decoding);
    }

    private static async Task<BodyWritten> DecodeBodyAsync(RecordedExchange exchange, IReadOnlyList<KeyValuePair<string, string>> headers, ITransferContext context, RecordedContentDecoding decoding)
    {
        await WriteIfGivenAsync(context.Http!.ContentCodedBodyTap, exchange.Body, context.CancellationToken);
        var decoded = await decoding(headers, exchange.Body, context.Output, DecodedLimitOf(context), context.CancellationToken);
        return new(exchange.Body.Length, decoded.BytesTransferred, decoded.IsSuccess ? null : decoded);
    }

    private static long? DecodedLimitOf(ITransferContext context) => context.MaxFileSize is > 0 ? context.MaxFileSize : null;

    private static bool IsDecoded(HttpRequestOptions http, IReadOnlyList<KeyValuePair<string, string>> headers) =>
        http.Compressed && ValueOf(headers, "Content-Encoding") is not null;

    // A recording that holds less than the response is never replayed as the whole of it (EXT-306): a 206 for a request
    // with a Content-Range for a request that asked no range, or a body shorter or longer than its Content-Length.
    private static bool IsPartOfAResponse(RecordedExchange exchange, IReadOnlyList<KeyValuePair<string, string>> headers, ITransferContext context) =>
        exchange.StatusCode == 206 && ValueOf(headers, "Content-Range") is not null && ExchangeKey.RangeOf(context) is null || MissesContentLength(exchange, headers);

    private static bool MissesContentLength(RecordedExchange exchange, IReadOnlyList<KeyValuePair<string, string>> headers) =>
        HasBody(exchange)
        && ValueOf(headers, "Transfer-Encoding") is null
        && long.TryParse(ValueOf(headers, "Content-Length"), NumberStyles.None, CultureInfo.InvariantCulture, out var length)
        && length != exchange.Body.Length;

    private static bool HasBody(RecordedExchange exchange) =>
        exchange.Method != "HEAD" && exchange.StatusCode is >= 200 and not 204 and not 304;

    private static string? ValueOf(IReadOnlyList<KeyValuePair<string, string>> headers, string name) =>
        headers.FirstOrDefault(field => field.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private sealed record BodyWritten(long Downloaded, long? Delivered, TransferResult? Failure);

    private static bool ExceedsMaxFileSize(RecordedExchange exchange, ITransferContext context) =>
        context.MaxFileSize is > 0 and long limit && exchange.Body.Length > limit;

    // An upload that cannot seek, such as standard input, is read into memory so it can be keyed and still sent.
    private static async Task<ITransferContext> ReadableAgainAsync(ITransferContext context)
    {
        if (context.Upload is not { CanSeek: false } upload)
        {
            return context;
        }

        MemoryStream content = new();
        await upload.CopyToAsync(content, context.CancellationToken);
        content.Position = 0;
        return context.WithUpload(content);
    }

    /// <summary>The result <paramref name="failMode" /> makes of the recorded status: a failure for -f and --fail-with-body.</summary>
    private static TransferResult OutcomeOf(RecordedExchange exchange, HttpFailMode failMode, long written) =>
        failMode == HttpFailMode.None
            ? TransferResult.Success(written)
            : TransferResult.Failure(CurlExitCode.HttpReturnedError, $"The requested URL returned error: {exchange.StatusCode}", failMode == HttpFailMode.FailWithBody ? written : 0);

    /// <summary>The recorded 3xx's <c>Location</c> resolved against the request URL, or <see langword="null" /> when there is none.</summary>
    private static string? RedirectTarget(RecordedExchange exchange, IReadOnlyList<KeyValuePair<string, string>> headers)
    {
        var location = headers.FirstOrDefault(field => field.Key.Equals("Location", StringComparison.OrdinalIgnoreCase)).Value;
        return exchange.StatusCode is >= 300 and < 400 ? Resolve(exchange.Url, location) : null;
    }

    private static string? Resolve(string requestUrl, string? location) =>
        !string.IsNullOrEmpty(location)
            && Uri.TryCreate(requestUrl, UriKind.Absolute, out var request)
            && Uri.TryCreate(request, location, out var target)
            ? target.AbsoluteUri
            : null;

    private static async Task<TransferResult> RecordAsync(
        ExchangeDirectory directory,
        RecordedExchange recorded,
        string key,
        ITransferContext context,
        Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        using MemoryStream body = new();
        using MemoryStream head = new();
        using MemoryStream dumpedHead = new();
        using MemoryStream coded = new();
        var result = await next(Buffered(context, body, head, dumpedHead, coded));
        await WriteIfGivenAsync(context.Http!.ContentCodedBodyTap, coded.ToArray(), context.CancellationToken);
        await WriteIfGivenAsync(context.HeaderOutput, head.ToArray(), context.CancellationToken);
        await WriteIfGivenAsync(context.DumpHeaderOutput, dumpedHead.ToArray(), context.CancellationToken);
        await context.Output.WriteAsync(body.ToArray(), context.CancellationToken);
        if (result is { IsSuccess: true, Report: { } report })
        {
            var failure = await TryRecordAsync(directory, key, AsReceived(recorded with { Url = CredentialQueryRedactor.Redacted(recorded.Url), StatusCode = report.ResponseCode, Head = RedactedHead(head.ToArray()), Body = body.ToArray() }, coded.ToArray(), context.Http.Compressed), context.CancellationToken);
            if (failure is not null)
            {
                return failure;
            }
        }

        return result;
    }

    // The transfer with its outputs held back, and under --compressed its coded bytes kept.
    private static ITransferContext Buffered(ITransferContext context, Stream body, Stream head, Stream dumpedHead, Stream coded)
    {
        var held = context.WithOutputs(body, head, context.DumpHeaderOutput is null ? null : dumpedHead);
        return context.Http!.Compressed ? held.WithContentCodedBodyTap(coded) : held;
    }

    // A recording holds the body as the server sent it, so a replay decodes it, or not, as a live transfer would
    // (EXT-337). Where the coded bytes were not had (a coding under Transfer-Encoding), the decoded body is kept and
    // the head's Content-Encoding and Content-Length, which describe other bytes, are left out.
    private static RecordedExchange AsReceived(RecordedExchange decoded, byte[] coded, bool keepsCodedBody)
    {
        if (coded.Length > 0)
        {
            return decoded with { Body = coded };
        }

        var headers = RecordedHead.FieldsOfLastResponse(decoded.Head);
        return keepsCodedBody && decoded.Body.Length > 0 && ValueOf(headers, "Content-Encoding") is not null
            ? decoded with { Head = WithoutCodingFields(decoded.Head) }
            : decoded;
    }

    private static byte[] WithoutCodingFields(byte[] head) =>
        Encoding.Latin1.GetBytes(CodingFieldLine.Replace(Encoding.Latin1.GetString(head), string.Empty));

    /// <summary>Writes the exchange; a failure is exit 23 naming <c>--record</c> and the directory, as --har names its file.</summary>
    private static async Task<TransferResult?> TryRecordAsync(ExchangeDirectory directory, string key, RecordedExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            await directory.WriteAsync(key, exchange, cancellationToken);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return TransferResult.Failure(CurlExitCode.WriteError, $"Failed writing the --record directory {directory.Path}");
        }
    }

    private static async Task WriteIfGivenAsync(Stream? output, byte[] bytes, CancellationToken cancellationToken)
    {
        if (output is not null)
        {
            await output.WriteAsync(bytes, cancellationToken);
        }
    }

    /// <summary>Reads header fields from a recorded head.</summary>
    private static class RecordedHead
    {
        /// <summary>The fields of the last response in <paramref name="head" />, after its last status line.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> FieldsOfLastResponse(byte[] head)
        {
            var lines = Encoding.Latin1.GetString(head).Split('\n').Select(line => line.TrimEnd('\r')).ToList();
            var start = lines.FindLastIndex(line => line.StartsWith("HTTP/", StringComparison.Ordinal)) + 1;
            return [.. lines.Skip(start)
                .Select(line => line.Split(':', 2))
                .Where(parts => parts.Length == 2)
                .Select(parts => new KeyValuePair<string, string>(parts[0].Trim(), parts[1].Trim()))];
        }
    }
}

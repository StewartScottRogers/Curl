using System.Security.Cryptography;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.ContentDigest;

/// <summary>
/// The <c>--content-digest</c> transfer hook (ADR-1094). On the way out it asks for the server's digests
/// (<c>Want-Content-Digest</c>, <c>Want-Repr-Digest</c>, RFC 9530 §4) and gives a <c>-d</c> body's SHA-256
/// <c>Content-Digest</c> (§2) and <c>Repr-Digest</c> (§3), the same value since curl sends the body with no
/// content coding; a field <c>-H</c> already gave is left to it. On the way back it hashes the body as it is
/// written and fails the transfer with exit 56 when a <c>Content-Digest</c> or <c>Repr-Digest</c> member for
/// SHA-256 or SHA-512 does not match; other algorithms are ignored (§2). Both digests are over the bytes as the
/// server encoded them (§2, §3), so with <c>--compressed</c> the hook hashes a content-coded body before curl decodes
/// it (<see cref="TransferContextContentCodedBodyTap" />). <c>Repr-Digest</c> is checked only against a whole
/// representation, not a 206, and neither is checked for a response with no content (<c>-I</c>, 304), or when
/// <c>--tr-encoding</c> decodes a Transfer-Encoding before the content coding, which leaves no encoded bytes to hash.
/// </summary>
internal sealed class ContentDigestTransferHook : ITransferHook
{
    private const string ContentDigest = "Content-Digest";

    private const string ReprDigest = "Repr-Digest";

    private const string WantedDigests = DigestAlgorithms.Sha256 + "=10, " + DigestAlgorithms.Sha512 + "=5";

    private const int PartialContent = 206;

    private const int NotModified = 304;

    public IEnumerable<string> RequestHeadersFor(ITransferContext context)
    {
        var http = context.Http!;
        List<KeyValuePair<string, string>> fields =
        [
            new("Want-" + ContentDigest, WantedDigests),
            new("Want-" + ReprDigest, WantedDigests),
        ];
        if (http.Body is BytesBody body)
        {
            var digest = DigestField.Format(DigestAlgorithms.Sha256, SHA256.HashData(body.Content.Span));
            fields.Add(new(ContentDigest, digest));
            fields.Add(new(ReprDigest, digest));
        }

        return fields.Where(field => !GivesField(http.Headers, field.Key)).Select(field => field.Key + ": " + field.Value);
    }

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.Http is null)
        {
            return await next(context);
        }

        await using DigestingStream received = new(context.Output);
        await using DigestingStream encoded = new(Stream.Null);
        var hooked = context.WithOutputs(received, context.HeaderOutput, context.DumpHeaderOutput);
        var result = await next(context.Http.Compressed ? hooked.WithContentCodedBodyTap(encoded) : hooked);
        return HasContentToCheck(context, result) && DigestedBody(context.Http, result.Report!, received, encoded) is { } body && MismatchIn(result.Report!, body) is { } message
            ? TransferResult.Failure(CurlExitCode.RecvError, message, result.BytesTransferred) with { Report = result.Report }
            : result;
    }

    private static bool GivesField(IEnumerable<string> headers, string name) =>
        headers.Any(header => header.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase));

    private static bool HasContentToCheck(ITransferContext context, TransferResult result) =>
        result is { IsSuccess: true, Report: { ResponseCode: not NotModified } report }
        && !context.NoBody;

    /// <summary>The body the digests cover: what was written, or for a content-coded response curl decoded, the encoded bytes; <see langword="null" /> when curl decoded without any reaching the tap.</summary>
    private static DigestingStream? DigestedBody(HttpRequestOptions http, TransferReport report, DigestingStream received, DigestingStream encoded) =>
        !(http.Compressed && IsContentCoded(report.ResponseHeaders)) ? received : encoded.BytesWritten > 0 ? encoded : null;

    private static bool IsContentCoded(IReadOnlyList<KeyValuePair<string, string>> headers) =>
        FieldValueOf(headers, "Content-Encoding") is { } coding && !coding.Trim().Equals("identity", StringComparison.OrdinalIgnoreCase);

    private static string? MismatchIn(TransferReport report, DigestingStream received) =>
        MismatchOf(ContentDigest, report.ResponseHeaders, received)
        ?? (report.ResponseCode == PartialContent ? null : MismatchOf(ReprDigest, report.ResponseHeaders, received));

    private static string? MismatchOf(string field, IReadOnlyList<KeyValuePair<string, string>> headers, DigestingStream received)
    {
        foreach (var (algorithm, expected) in DigestField.Parse(FieldValueOf(headers, field)))
        {
            if (received.DigestOf(algorithm) is { } actual && !CryptographicOperations.FixedTimeEquals(actual, expected))
            {
                return $"{field} {algorithm} does not match the response body";
            }
        }

        return null;
    }

    private static string? FieldValueOf(IReadOnlyList<KeyValuePair<string, string>> headers, string name)
    {
        var values = headers.Where(header => header.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).ToList();
        return values.Count == 0 ? null : string.Join(", ", values);
    }
}

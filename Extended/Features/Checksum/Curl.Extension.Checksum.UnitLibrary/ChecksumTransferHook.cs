using System.Security.Cryptography;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Checksum;

/// <summary>
/// The hook <c>--checksum</c> gives (ADR-1096): it hashes the response body on its way to curl's output and, when
/// the transfer otherwise succeeded, fails it with exit 61 (<see cref="CurlExitCode.BadContentEncoding" />) unless
/// the digest is the one expected. An http or https error response is not the download, so another digest fails it with exit 22
/// (<see cref="CurlExitCode.HttpReturnedError" />) instead, which <c>--retry</c> retries for a transient status (ADR-1833). A resumed download (<c>-C</c> past offset 0) is refused with exit 2 before it starts,
/// because the hook sees only the received bytes, not the file prefix the digest also covers (ADR-1344). The body
/// is written as it arrives, as curl leaves a failed transfer's output.
/// </summary>
/// <param name="expected">The digest the body must have.</param>
internal sealed class ChecksumTransferHook(ExpectedChecksum expected) : ITransferHook
{
    /// <summary>Gets the digest the body must have.</summary>
    public ExpectedChecksum Expected { get; } = expected;

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.ResumeFrom is > 0)
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, "--checksum cannot verify a resumed download (-C): the hook hashes only the bytes received, not the file prefix the digest also covers");
        }

        using var hash = Expected.CreateHash();
        await using var hashing = new HashingStream(context.Output, hash);
        var result = await next(context.WithOutputs(hashing, context.HeaderOutput, context.DumpHeaderOutput)).ConfigureAwait(false);
        var digest = hash.GetHashAndReset();
        return !result.IsSuccess || IsFollowedRedirect(context, result) || CryptographicOperations.FixedTimeEquals(digest, Expected.Digest)
            ? result
            : MismatchOf(context, result, digest);
    }

    private TransferResult MismatchOf(ITransferContext context, TransferResult result, byte[] digest) =>
        result.Report is { ResponseCode: >= 400 } report && IsHttp(context, report)
            ? result with { ExitCode = CurlExitCode.HttpReturnedError, ErrorMessage = $"The requested URL returned error: {report.ResponseCode} (--checksum verifies no error response)" }
            : result with { ExitCode = CurlExitCode.BadContentEncoding, ErrorMessage = $"checksum mismatch: expected {Expected.Format(Expected.Digest)}, got {Expected.Format(digest)}" };

    // An ftp transfer can succeed with a 4xx reply (426 after a -r range); --retry retries that only while the failure is not exit 22.
    private static bool IsHttp(ITransferContext context, TransferReport report) =>
        (report.EffectiveUrl is { } effective && CurlUrl.TryParse(effective, pathAsIs: false, out var last) ? last.Scheme : context.Url.Scheme) is "http" or "https";

    // With -L the redirect follower calls the hook once per hop; only the last response's body is the output (BL-5122).
    private static bool IsFollowedRedirect(ITransferContext context, TransferResult result) =>
        context.Http is { FollowRedirects: true } http && MayFollowAnother(http) && IsRedirect(result);

    private static bool MayFollowAnother(HttpRequestOptions http) =>
        http.MaxRedirects < 0 || http.RedirectsFollowed < http.MaxRedirects;

    private static bool IsRedirect(TransferResult result) =>
        result.Report is { ResponseCode: >= 300 and < 400, RedirectUrl: not null };
}

using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>Makes a resumable upload's last response the transfer's: its body, its <c>-i</c> and <c>-D</c> headers as curl's handler wrote them, and its result.</summary>
internal static class ResumableUploadOutcome
{
    /// <summary>Writes <paramref name="response" /> to the transfer's outputs and gives the transfer's result.</summary>
    /// <param name="context">The transfer.</param>
    /// <param name="response">The last exchange.</param>
    /// <param name="uploadSize">The upload's length in bytes.</param>
    /// <returns>
    /// Success; or <see cref="CurlExitCode.HttpReturnedError" /> (22) with <c>-f</c> and a status of 400 or more, as curl's
    /// handler gives it, and whenever <see cref="ResumableUploadExchange.LeavesUploadIncomplete" />.
    /// </returns>
    public static async Task<TransferResult> WriteAsync(ITransferContext context, ResumableUploadExchange response, long uploadSize)
    {
        var fail = context.Http?.Fail ?? HttpFailMode.None;
        var failed = fail != HttpFailMode.None && response.StatusCode >= 400;
        if (!(failed && fail == HttpFailMode.Fail))
        {
            await WriteResponseAsync(context, response);
        }

        var report = ReportOf(response, uploadSize);
        return ErrorOf(response, failed) is { } error
            ? TransferResult.Failure(CurlExitCode.HttpReturnedError, error) with { Report = report }
            : TransferResult.Success(response.Body.Length) with { Report = report };
    }

    private static TransferReport ReportOf(ResumableUploadExchange response, long uploadSize) => new()
    {
        ResponseCode = response.StatusCode,
        HttpVersion = HttpVersion.Version11,
        Method = response.Method,
        ResponseHeaders = response.Headers,
        HeaderSize = response.Head.Length,
        UploadSize = response.SentNoUploadBytes ? 0 : uploadSize,
        DownloadSize = response.Body.Length,
    };

    private static string? ErrorOf(ResumableUploadExchange response, bool failed)
    {
        if (failed)
        {
            return $"The requested URL returned error: {response.StatusCode}";
        }

        return response.LeavesUploadIncomplete
            ? $"The upload is incomplete: the server answered {response.Method} with {response.StatusCode}."
            : null;
    }

    /// <summary>
    /// Writes a redirected exchange's head and body as curl writes a followed response's, and gives the result curl's
    /// redirect follower follows to the target, where the upload starts over.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="redirected">An exchange whose <see cref="ResumableUploadExchange.Redirect" /> is set.</param>
    /// <returns>Success with the redirect response's report.</returns>
    /// <exception cref="ResumableUploadTransferException">The status is 303, which curl follows without the upload's body.</exception>
    public static async Task<TransferResult> HandToRedirectFollowerAsync(ITransferContext context, ResumableUploadExchange redirected)
    {
        if (redirected.StatusCode == (int)HttpStatusCode.SeeOther)
        {
            throw ResumableUploadTransferException.UnfollowableRedirect(redirected);
        }

        await WriteResponseAsync(context, redirected);
        return TransferResult.Success(redirected.Body.Length) with { Report = redirected.Redirect };
    }

    private static async Task WriteResponseAsync(ITransferContext context, ResumableUploadExchange response)
    {
        await WriteHeadAsync(context.HeaderOutput, response.Head, context.CancellationToken);
        await WriteHeadAsync(context.DumpHeaderOutput, response.Head, context.CancellationToken);
        await context.Output.WriteAsync(response.Body, context.CancellationToken);
    }

    private static async Task WriteHeadAsync(Stream? output, byte[] head, CancellationToken cancellationToken)
    {
        if (output is not null)
        {
            await output.WriteAsync(head, cancellationToken);
        }
    }
}

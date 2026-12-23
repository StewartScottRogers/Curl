using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// Creates an upload, appends its content to the upload resource the creation's <c>Location</c> names, and after a
/// broken connection, or an append answered 409 (a mismatched offset), retrieves the server's offset and appends from
/// there, resuming at most a fixed number of times. After a 2xx append stating an offset short of the whole upload, the
/// rest is appended from it while it advances (ADR-1742). An append or offset retrieval refused for good, or a last
/// append that leaves the upload short, leaves it incomplete (ADR-1685, ADR-1742).
/// </summary>
/// <param name="protocol">What tus or the IETF draft sends at each step.</param>
/// <param name="session">Sends the requests.</param>
/// <param name="maxResumptions">How many times a broken step is tried again.</param>
internal sealed class ResumableUploadFlow(IResumableUploadProtocol protocol, ResumableUploadSession session, int maxResumptions)
{
    /// <summary>Uploads <paramref name="body" /> to <paramref name="target" />.</summary>
    /// <param name="target">The transfer's URL.</param>
    /// <param name="body">The whole upload, seekable.</param>
    /// <returns>The last exchange: the append's, or a creation (a redirected one included) or offset retrieval answered with a failure.</returns>
    /// <exception cref="ResumableUploadTransferException">A step failed for good, or <c>-L</c> met a redirect of the append or offset retrieval, which cannot be followed.</exception>
    public async Task<ResumableUploadExchange> UploadAsync(Uri target, Stream body)
    {
        var creation = await CreateAsync(target, body.Length);
        return creation.IsSuccess ? await FillAsync(UploadResourceOf(target, creation), body) : creation;
    }

    // The creation has no body, only Content-Length: 0: curl's handler sends a request with a body, however empty,
    // as a --digest or --ntlm probe and again after a 2xx, creating a second upload resource (EXT-129, ADR-1428).
    private Task<ResumableUploadExchange> CreateAsync(Uri target, long length)
    {
        IReadOnlyList<KeyValuePair<string, string>> creationHeaders = [.. protocol.CreationHeaders(length), new("Content-Length", "0")];
        return ResumeAsync(_ => session.SendAsync(protocol.CreationMethod, target, creationHeaders), _ => false);
    }

    private static Uri UploadResourceOf(Uri target, ResumableUploadExchange creation) =>
        creation.FindHeader("Location") is { } location
            ? new Uri(target, location)
            : throw new ResumableUploadTransferException(
                CurlExitCode.HttpReturnedError, "The server did not create an upload resource: its creation response had no Location, so no upload bytes were sent.", canResume: false);

    // Appends the upload, retrieving the server's offset before each resumption.
    private async Task<ResumableUploadExchange> FillAsync(Uri upload, Stream body)
    {
        long offset = 0;
        var last = await ResumeAsync(async resuming =>
        {
            if (resuming)
            {
                var retrieval = await session.SendAsync("HEAD", upload, protocol.OffsetRetrievalHeaders);
                if (!retrieval.IsSuccess)
                {
                    return retrieval;
                }

                offset = OffsetIn(retrieval, body.Length);
            }

            return await AppendAsync(upload, body, offset);
        }, IsMismatchedOffset);
        return last.Redirect is null
            ? last with { LeavesUploadIncomplete = !last.IsSuccess || IsShort(last, body.Length) }
            : throw ResumableUploadTransferException.UnfollowableRedirect(last);
    }

    private static bool IsMismatchedOffset(ResumableUploadExchange response) => response.StatusCode == (int)HttpStatusCode.Conflict;

    // A 2xx append may hold less than was sent (EXT-240, ADR-1742): the rest goes from the offset it states, for as
    // long as that offset advances.
    private async Task<ResumableUploadExchange> AppendAsync(Uri upload, Stream body, long offset)
    {
        while (true)
        {
            var response = await session.SendAsync("PATCH", upload, protocol.AppendHeaders(offset), body, offset, protocol.AppendProbeHeaders(offset));
            if (!(response.IsSuccess && protocol.TryReadOffset(response, out var held) && held > offset && held < body.Length))
            {
                return response;
            }

            offset = held;
        }
    }

    private bool IsShort(ResumableUploadExchange response, long length) =>
        protocol.SaysUploadIncomplete(response) || (protocol.TryReadOffset(response, out var held) && held < length);

    private long OffsetIn(ResumableUploadExchange retrieval, long length) =>
        protocol.TryReadOffset(retrieval, out var offset) && offset <= length
            ? offset
            : throw new ResumableUploadTransferException(
                CurlExitCode.WeirdServerReply, $"The offset retrieval response gave no Upload-Offset within the upload's {length} bytes.", canResume: false);

    private async Task<ResumableUploadExchange> ResumeAsync(
        Func<bool, Task<ResumableUploadExchange>> step, Func<ResumableUploadExchange, bool> answerCanResume)
    {
        for (var resumptions = 0; ; resumptions++)
        {
            try
            {
                var response = await step(resumptions > 0);
                if (!(answerCanResume(response) && resumptions < maxResumptions))
                {
                    return response;
                }
            }
            catch (ResumableUploadTransferException exception) when (exception.CanResume && resumptions < maxResumptions)
            {
            }
        }
    }
}

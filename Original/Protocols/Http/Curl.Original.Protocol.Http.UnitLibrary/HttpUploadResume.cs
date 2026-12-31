using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// A <c>-T</c> upload source made ready to send, and the failure curl 8.23.0 reports instead of
/// sending when <c>-C</c> asks to resume it: HTTP cannot resume an upload (upstream test33,
/// test1041).
/// </summary>
/// <remarks>
/// With no offset, or an offset of 0, the source is sent from its position. Any other offset, and
/// <c>-C -</c>, fail with exit 43 <c>HTTP upload cannot be resumed</c> once connected, before a
/// byte is sent (decided under ADR-1531; curl 8.22.0 resumed such uploads with a
/// <c>Content-Range</c>).
/// </remarks>
internal sealed class HttpUploadResume
{
    private HttpUploadResume(long? length, HttpTransferException? failure)
    {
        Length = length;
        Failure = failure;
    }

    /// <summary>
    /// Gets the number of bytes left to send, or <see langword="null" /> when the source cannot
    /// seek and its length is unknown.
    /// </summary>
    internal long? Length { get; }

    /// <summary>
    /// Gets the failure the transfer ends with once connected, before anything is sent, or
    /// <see langword="null" /> when the upload can be sent.
    /// </summary>
    internal HttpTransferException? Failure { get; }

    /// <summary>
    /// Makes <paramref name="upload" /> ready to send, or gives the failure for a resume.
    /// </summary>
    /// <param name="upload">The <c>-T</c> source, at the position its bytes start from.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset, or <see langword="null" /> without <c>-C</c>.</param>
    /// <param name="fromUnknownOffset">
    /// <see langword="true" /> for <c>-C -</c> (<see cref="ITransferContext.ResumeUploadFromUnknownOffset" />),
    /// which curl 8.23.0 refuses like any other offset.
    /// </param>
    /// <returns>The upload, with its failure when a resume was asked for.</returns>
    internal static HttpUploadResume Of(Stream upload, long? resumeFrom, bool fromUnknownOffset = false)
    {
        long? length = upload.CanSeek ? upload.Length - upload.Position : null;
        bool resumes = fromUnknownOffset || resumeFrom.GetValueOrDefault() != 0;
        return new HttpUploadResume(length, resumes ? Refusal() : null);
    }

    // curl 8.24.0 -v says the message as an info line and leaves the connection, which carried nothing, intact (BL-7675).
    private static HttpTransferException Refusal() =>
        new(CurlExitCode.BadFunctionArgument, HttpTransferMessages.UploadCannotBeResumed)
        {
            InfoLines = [HttpTransferMessages.UploadCannotBeResumed],
            LeavesConnectionIntact = true,
        };
}

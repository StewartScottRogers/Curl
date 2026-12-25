using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>What the curl tool's <c>-C</c> makes of a reply's head (<see cref="RtspResumeCheck" />).</summary>
internal enum RtspResumeOutcome
{
    /// <summary>The reply is taken as it stands: nothing is resumed, or it has a <c>Content-Range</c>.</summary>
    Unaffected,

    /// <summary>A <c>416</c>: the body is read and thrown away, and the transfer succeeds.</summary>
    IgnoresBody,

    /// <summary>The <c>Content-Length</c> equals the offset: the body is written and the connection closed.</summary>
    AlreadyDownloaded,

    /// <summary>The server took no notice of the offset: exit 33.</summary>
    Refused,
}

/// <summary>
/// Judges a reply to a transfer with a <c>-C</c> offset as curl 8.24.0's HTTP code does for RTSP too (measured,
/// BL-7018): curl sends no <c>Range</c> on its <c>OPTIONS</c>, yet still expects the reply to resume.
/// </summary>
internal static class RtspResumeCheck
{
    /// <summary>The exit 33 message.</summary>
    internal const string CannotResume = "HTTP server does not seem to support byte ranges. Cannot resume.";

    /// <summary>The <c>-v</c> line for a <c>Content-Length</c> equal to the offset.</summary>
    internal const string EntireDocumentDownloaded = "The entire document is already downloaded";

    private const int RangeNotSatisfiableStatusCode = 416;

    /// <summary>Judges <paramref name="head" /> against the <c>-C</c> offset.</summary>
    /// <param name="resumeFrom">The <c>-C</c> offset, or <see langword="null" /> when not resuming.</param>
    /// <param name="head">The reply's head.</param>
    /// <returns>What the offset makes of the reply.</returns>
    internal static RtspResumeOutcome Judge(long? resumeFrom, RtspReplyHead head)
    {
        if (resumeFrom is null or 0)
        {
            return RtspResumeOutcome.Unaffected;
        }

        if (head.StatusCode == RangeNotSatisfiableStatusCode)
        {
            return RtspResumeOutcome.IgnoresBody;
        }

        return JudgeByContentHeaders(resumeFrom.Value, head);
    }

    private static RtspResumeOutcome JudgeByContentHeaders(long resumeFrom, RtspReplyHead head)
    {
        if (head.HeaderLines.Any(line => line.Key.Equals("Content-Range", StringComparison.OrdinalIgnoreCase)))
        {
            return RtspResumeOutcome.Unaffected;
        }

        return head.ContentLength == resumeFrom ? RtspResumeOutcome.AlreadyDownloaded : RtspResumeOutcome.Refused;
    }
}

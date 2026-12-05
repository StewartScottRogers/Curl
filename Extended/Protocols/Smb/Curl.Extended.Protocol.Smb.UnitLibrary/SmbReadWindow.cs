using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// The part of the file a download reads: from <see cref="Start" /> up to but not including
/// <see cref="End" />, as <c>-C</c> (resume) or <c>-r</c> (range) asked. A transfer with neither
/// reads the whole file and does not stop at <see cref="End" />, so it keeps reading until a
/// read comes back short, as curl does.
/// </summary>
/// <param name="Start">The offset of the first byte to read.</param>
/// <param name="End">The offset after the last byte to read, never past the file's size.</param>
/// <param name="StopsAtEnd">Whether the download ends on reaching <paramref name="End" /> rather than on a short read.</param>
internal readonly record struct SmbReadWindow(long Start, long End, bool StopsAtEnd)
{
    /// <summary>Whether a download that has read up to <paramref name="offset" /> has read all this window asks for.</summary>
    /// <param name="offset">The offset of the next byte to read.</param>
    /// <returns><see langword="true" /> when the window stops at its end and <paramref name="offset" /> has reached it.</returns>
    public bool EndsAt(long offset) => StopsAtEnd && offset >= End;

    /// <summary>Drops the bytes of a read that lie past the window, as a server may send a full piece.</summary>
    /// <param name="data">The bytes one read returned, which began at <paramref name="offset" />.</param>
    /// <param name="offset">The file offset the read began at.</param>
    /// <returns>The part of <paramref name="data" /> inside the window.</returns>
    public ReadOnlyMemory<byte> Trim(ReadOnlyMemory<byte> data, long offset) =>
        StopsAtEnd && data.Length > End - offset ? data[..(int)(End - offset)] : data;

    /// <summary>The read window for a download that asked for the whole file.</summary>
    /// <param name="size">The file's size, from the open response.</param>
    /// <returns>The window from the first byte to the end, which keeps reading until a short read.</returns>
    public static SmbReadWindow WholeFile(long size) => new(0, size, false);

    /// <summary>
    /// Resolves <c>-C</c> and <c>-r</c> against the file's size. A resume (<see cref="ITransferContext.ResumeFrom" />
    /// above zero) reads from its offset to the end; otherwise a range reads its bytes, a last byte past the end
    /// of the file stopping at the end of the file, as HTTP and FTP do.
    /// </summary>
    /// <param name="context">The transfer, whose <c>-C</c> and <c>-r</c> are read.</param>
    /// <param name="size">The file's size, from the open response.</param>
    /// <param name="exitCode">When the window cannot be read, the exit code: 36 for a resume past the end, 33 for a range that starts past it.</param>
    /// <returns>The window, or <see langword="null" /> when the file has no such bytes.</returns>
    public static SmbReadWindow? Resolve(ITransferContext context, long size, out CurlExitCode exitCode)
    {
        exitCode = CurlExitCode.Ok;
        long resumeFrom = context.ResumeFrom.GetValueOrDefault();
        if (resumeFrom > 0)
        {
            exitCode = CurlExitCode.BadDownloadResume;
            return resumeFrom <= size ? new SmbReadWindow(resumeFrom, size, true) : null;
        }

        if (context.Range is not { } range)
        {
            return WholeFile(size);
        }

        exitCode = CurlExitCode.RangeError;
        return range.Kind == ByteRangeKind.Suffix
            ? new SmbReadWindow(Math.Max(0, size - range.SuffixLength!.Value), size, true)
            : range.FirstBytePosition!.Value >= size
                ? null
                : new SmbReadWindow(range.FirstBytePosition.Value, Math.Min(size, (range.LastBytePosition ?? long.MaxValue - 1) + 1), true);
    }
}

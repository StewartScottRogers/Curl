using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Message;

/// <summary>
/// Reads an upload as the texts of its messages, one per line: LF and CRLF endings are dropped, empty lines skipped, and
/// a last line without an ending kept as it is. Only one read buffer and the current line are held, and a line longer
/// than <see cref="MaximumLineLength" /> is refused with exit 55, so a whole upload is never held in memory (ADR-1971).
/// </summary>
/// <param name="upload">The data to read.</param>
internal sealed class SyslogUploadLineReader(Stream upload)
{
    /// <summary>The most bytes one line, without its ending, may hold.</summary>
    public const int MaximumLineLength = 1024 * 1024;

    private const int BufferSize = 16 * 1024;

    private readonly byte[] buffer = new byte[BufferSize];
    private readonly MemoryStream line = new();
    private int start;
    private int end;
    private long filled;

    /// <summary>Gets how many bytes of the upload the lines read so far took.</summary>
    public long BytesConsumed => filled - (end - start);

    /// <summary>Reads the next line that is not empty.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The line without its ending, or <see langword="null" /> when no line is left.</returns>
    /// <exception cref="SyslogException">The line is longer than <see cref="MaximumLineLength" /> (exit 55).</exception>
    public async ValueTask<byte[]?> ReadLineAsync(CancellationToken cancellationToken)
    {
        while (start < end || await FillAsync(cancellationToken).ConfigureAwait(false))
        {
            if (TakeToLineFeed() && TakeLine(endedByLineFeed: true) is { } ended)
            {
                return ended;
            }
        }

        return TakeLine(endedByLineFeed: false);
    }

    private async ValueTask<bool> FillAsync(CancellationToken cancellationToken)
    {
        start = 0;
        end = await upload.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        filled += end;
        return end > 0;
    }

    /// <summary>Moves the buffered bytes of the current line into it, and says whether its line feed was among them.</summary>
    private bool TakeToLineFeed()
    {
        int lineFeed = Array.IndexOf(buffer, (byte)'\n', start, end - start);
        int stop = lineFeed < 0 ? end : lineFeed;
        line.Write(buffer, start, stop - start);
        start = lineFeed < 0 ? end : lineFeed + 1;

        // One byte more than the limit can be the CR of a CRLF ending.
        if (line.Length > MaximumLineLength + 1)
        {
            throw TooLong();
        }

        return lineFeed >= 0;
    }

    /// <summary>Gives the current line without its ending, or <see langword="null" /> when it is empty, and starts the next.</summary>
    private byte[]? TakeLine(bool endedByLineFeed)
    {
        byte[] bytes = line.ToArray();
        line.SetLength(0);
        int length = endedByLineFeed ? LengthBeforeCarriageReturn(bytes) : bytes.Length;
        if (length > MaximumLineLength)
        {
            throw TooLong();
        }

        return length == 0 ? null : bytes[..length];
    }

    private static int LengthBeforeCarriageReturn(byte[] bytes) =>
        bytes is [.., (byte)'\r'] ? bytes.Length - 1 : bytes.Length;

    private static SyslogException TooLong() => new(
        CurlExitCode.SendError,
        $"A line of the upload is longer than the {MaximumLineLength} bytes one syslog message may carry here");
}

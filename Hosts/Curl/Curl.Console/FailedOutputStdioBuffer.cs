using System.Globalization;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Decides what curl says of each write to an output that has failed, by counting what the C stdio buffer in front of it
/// would hold. Both <see cref="DeferredOutputFileStream" /> and <see cref="StandardOutputFailureDeferringStream" /> ask it.
/// </summary>
/// <remarks>
/// As glibc's and Windows' C libraries do (measured with curl 8.24.0 and <c>/dev/full</c>, BL-7533; ADR-2014):
/// <list type="bullet">
/// <item>a body write the buffer has room for succeeds, and the failure shows when the output is closed or flushed;</item>
/// <item>one that overflows it fails, having accepted the room that was left;</item>
/// <item>under <c>-N</c> one the buffer has room for fails too, because curl flushes it;</item>
/// <item>a <c>-i</c> or <c>-I</c> header line (<see cref="IncludedHeaderLineStream" />) never fails, and one that overflows
/// the buffer leaves it empty.</item>
/// </list>
/// </remarks>
internal sealed class FailedOutputStdioBuffer
{
    /// <summary>The size of the buffer: the smallest write to a failed output that fails at once.</summary>
    internal const int Size = 4096;

    /// <summary>The bytes offered since the output failed, the write that failed included.</summary>
    private long bytesOffered;

    /// <summary>Gets a value indicating whether the output has failed, so bytes it was given are lost.</summary>
    internal bool HasFailed { get; private set; }

    /// <summary>Gets or sets a value indicating whether the transfer is under <c>-N</c>, so curl flushes each body write.</summary>
    internal bool IsUnbuffered { get; set; }

    /// <summary>
    /// Gets the size of the body write that could not be flushed under <c>-N</c>, which curl reports as
    /// <see cref="UnflushedWriteMessage" />, or <see langword="null" /> while none has failed so.
    /// </summary>
    internal int? UnflushedWriteLength { get; private set; }

    /// <summary>Notes that the output has failed, without a write.</summary>
    internal void MarkFailed() => HasFailed = true;

    /// <summary>Forgets the failure and what the buffer held.</summary>
    internal void Clear()
    {
        HasFailed = false;
        bytesOffered = 0;
        UnflushedWriteLength = null;
    }

    /// <summary>Forgets <see cref="UnflushedWriteLength" />, once it has been reported.</summary>
    internal void ClearUnflushedWrite() => UnflushedWriteLength = null;

    /// <summary>
    /// Takes a write to the failed output, whose bytes are lost, and says how curl answers it.
    /// </summary>
    /// <param name="count">The size of the write.</param>
    /// <param name="isHeaderLine">Whether curl's header callback writes it, which ignores a failure.</param>
    /// <returns>The failure to report, or <see langword="null" /> when curl's write succeeds.</returns>
    internal OutputWriteFailedException? FailureOfWrite(int count, bool isHeaderLine)
    {
        HasFailed = true;
        long offeredBefore = bytesOffered;
        bytesOffered += count;
        bool overflows = bytesOffered >= Size;
        if (isHeaderLine)
        {
            bytesOffered = overflows ? 0 : bytesOffered;
            return null;
        }

        return overflows ? OverflowFailure(offeredBefore) : UnflushedFailure(count);
    }

    /// <summary>curl's message for a write callback that failed: the output was not opened, or not flushed under <c>-N</c>.</summary>
    /// <param name="length">The size of the write.</param>
    /// <returns><c>client returned ERROR on write of N bytes</c>.</returns>
    internal static string UnflushedWriteMessage(long length) =>
        string.Create(CultureInfo.InvariantCulture, $"client returned ERROR on write of {length} bytes");

    /// <summary>Words a transfer's failure as curl does when a body write could not be flushed under <c>-N</c>.</summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns>Exit 23 with <see cref="UnflushedWriteMessage" />, or <paramref name="result" /> when no write failed so.</returns>
    internal TransferResult WithUnflushedWrite(TransferResult result) =>
        UnflushedWriteLength is { } length
            ? result with { ExitCode = CurlExitCode.WriteError, ErrorMessage = UnflushedWriteMessage(length) }
            : result;

    private static OutputWriteFailedException OverflowFailure(long offeredBefore) =>
        new(offeredBefore == 0 ? 0 : (int)Math.Max(0, Size - offeredBefore), "The output has failed and its buffer is full.");

    private OutputWriteFailedException? UnflushedFailure(int count)
    {
        if (!IsUnbuffered)
        {
            return null;
        }

        UnflushedWriteLength = count;
        return new OutputWriteFailedException(0, "The output has failed and the write could not be flushed.");
    }
}

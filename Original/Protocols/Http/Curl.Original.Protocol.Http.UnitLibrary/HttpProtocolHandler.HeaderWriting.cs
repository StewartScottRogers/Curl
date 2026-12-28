using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that writes response header bytes to the header output.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Writes head or trailer bytes to the header output one line at a time, each line with
    /// its line feed, as curl 8.21.0 calls its write callback once per header line; nothing
    /// when there is no header output. A failed write reports that line's length, so an
    /// <c>-i -o</c> file that cannot be opened gives <c>client returned ERROR on write of 17
    /// bytes</c> for <c>HTTP/1.1 200 OK</c> (BL-2092), and carries how many bytes went out before that line
    /// (<see cref="HttpTransferException.HeadBytesWrittenBeforeFailure" />).
    /// </summary>
    /// <exception cref="HttpTransferException">The header output failed the write (exit 23).</exception>
    private static async ValueTask WriteHeadersAsync(Stream? headerOutput, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        if (headerOutput is null)
        {
            return;
        }

        int written = 0;
        try
        {
            while (written < bytes.Length)
            {
                ReadOnlyMemory<byte> rest = bytes[written..];
                int lineFeed = rest.Span.IndexOf((byte)'\n');
                // No line feed (-1 read as uint) is the whole remainder: the line ends at the last byte at the latest.
                int lineLength = (int)Math.Min((uint)lineFeed, (uint)(rest.Length - 1)) + 1;
                await WriteHeaderLineAsync(headerOutput, rest[..lineLength], cancellationToken).ConfigureAwait(false);
                written += lineLength;
            }
        }
        catch (HttpTransferException failure)
        {
            failure.HeadBytesWrittenBeforeFailure = written;
            throw;
        }
    }

    /// <summary>
    /// Writes the final head just read to the header output (<see cref="HttpResponseHeadReader.WriteHeadReportingEachHeaderFirstAsync" />).
    /// When a line's write fails, the exchange's head is left as curl 8.24.0 knows it then: the bytes before that line,
    /// the headers up to it, and no redirect URL (BL-7419).
    /// </summary>
    /// <exception cref="HttpTransferException">The header output failed the write (exit 23).</exception>
    private static async ValueTask WriteFinalHeadAsync(HttpResponseHeadReader headReader, HttpExchange exchange, HttpResponseHead head, Stream? headerOutput, CancellationToken cancellationToken)
    {
        try
        {
            await headReader.WriteHeadReportingEachHeaderFirstAsync(head.HeadBytes, bytes => WriteHeadersAsync(headerOutput, bytes, cancellationToken)).ConfigureAwait(false);
        }
        catch (HttpTransferException failure)
        {
            exchange.Head = head.WrittenUpTo(failure.HeadBytesWrittenBeforeFailure);
            exchange.RedirectUrl = null;
            throw;
        }
    }

    /// <summary>
    /// Writes one header line to the header output in one write. A failure is <c>client returned ERROR on write of
    /// N bytes</c>, as curl 8.24.0 says when its header callback fails (measured 2026-12-23, BL-7229), or, when the
    /// output says how many bytes it took, libcurl's <c>Failure writing output to destination</c> for a callback
    /// that took too few. Either is also the failure's <c>-v</c> line.
    /// </summary>
    /// <exception cref="HttpTransferException">The header output failed the write (exit 23).</exception>
    private static async ValueTask WriteHeaderLineAsync(Stream headerOutput, ReadOnlyMemory<byte> line, CancellationToken cancellationToken)
    {
        try
        {
            await headerOutput.WriteAsync(line, cancellationToken).ConfigureAwait(false);
        }
        catch (OutputWriteFailedException failure)
        {
            throw HttpTransferException.Failf(CurlExitCode.WriteError, HttpTransferMessages.OutputWriteFailed(line.Length, failure.BytesAccepted));
        }
        catch (IOException)
        {
            throw HttpTransferException.Failf(CurlExitCode.WriteError, HttpTransferMessages.ClientReturnedWriteError(line.Length));
        }
    }
}

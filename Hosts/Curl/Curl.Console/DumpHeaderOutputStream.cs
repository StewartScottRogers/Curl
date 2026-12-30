using System.Runtime.ExceptionServices;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// The stream a transfer's <c>-D</c> header lines are written through: every write is passed
/// to <paramref name="destination" /> and flushed at once, as curl 8.21.0's header callback
/// flushes after each header, and a failed write or flush prints
/// <c>curl: Failed writing headers to &lt;file&gt;</c> to <paramref name="failureReportOutput" />
/// before the failure is rethrown to the handler as a plain <see cref="IOException" />.
/// </summary>
/// <param name="destination">The <c>-D</c> destination: standard output or the named file.</param>
/// <param name="headerFile">The <c>-D</c> value as given, which the failure line names.</param>
/// <param name="failureReportOutput">
/// Standard error, or <see langword="null" /> when errors are not shown (<c>-s</c> without <c>-S</c>).
/// </param>
/// <remarks>
/// curl prints the line inside its header callback, at the moment the flush fails, so under
/// <c>-v</c> it comes before the handler's <c>* client returned ERROR on write of N bytes</c>
/// line (measured 2026-09-26, BL-111 Notes; BL-388). The stream owns neither
/// <paramref name="destination" /> nor <paramref name="failureReportOutput" /> and never disposes them.
/// </remarks>
internal sealed class DumpHeaderOutputStream(Stream destination, string headerFile, Stream? failureReportOutput) : Stream
{
    /// <summary>
    /// Gets a value indicating whether a failed write is a callback that took no bytes, with no failure line: curl 8.24.0's
    /// OpenSSL build with <c>-D -</c>, which says <c>Failure writing output to destination, passed N returned 0</c>
    /// (measured with standard output on <c>/dev/full</c> and on a pipe whose reader has ended, BL-7621). Its Schannel build, and every build with
    /// a named file, prints the failure line.
    /// </summary>
    public bool FailsAsShortWrite { get; init; }

    /// <summary>
    /// Gets the length of the first write that failed as a short write, or <see langword="null" /> when none did. The
    /// runner words the transfer's failure from it, for the handlers that report a failed header write their own way.
    /// </summary>
    public int? ShortWriteLength { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => false;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Gets curl's failure line, terminated, as UTF-8.</summary>
    private byte[] FailureLine => Encoding.UTF8.GetBytes($"curl: Failed writing headers to {headerFile}{Environment.NewLine}");

    /// <inheritdoc />
    /// <remarks>Does nothing: every write has already flushed the destination.</remarks>
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    private OutputWriteFailedException ShortWrite(int length, IOException failure)
    {
        ShortWriteLength ??= length;

        return new OutputWriteFailedException(0, failure.Message);
    }

    /// <inheritdoc />
    /// <exception cref="IOException">The destination failed the write or its flush.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        try
        {
            destination.Write(buffer, offset, count);
            destination.Flush();
        }
        catch (IOException exception) when (FailsAsShortWrite)
        {
            throw ShortWrite(count, exception);
        }
        catch (IOException)
        {
            if (failureReportOutput is not null)
            {
                failureReportOutput.Write(FailureLine);
                failureReportOutput.Flush();
            }

            throw;
        }
    }

    /// <inheritdoc />
    /// <exception cref="IOException">The destination failed the write or its flush.</exception>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        // The report is awaited after the catch, not inside it: an await inside a catch that
        // rethrows makes the compiler add a rethrow branch no exception can take.
        ExceptionDispatchInfo failure;
        try
        {
            await destination.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);

            return;
        }
        catch (IOException exception) when (FailsAsShortWrite)
        {
            throw ShortWrite(buffer.Length, exception);
        }
        catch (IOException exception)
        {
            // A plain IOException, whatever the destination threw: to the handler curl's header callback failed,
            // not a callback that took too few bytes (<c>client returned ERROR on write of N bytes</c>, BL-7229).
            failure = ExceptionDispatchInfo.Capture(new IOException(exception.Message, exception));
        }

        if (failureReportOutput is not null)
        {
            await failureReportOutput.WriteAsync(FailureLine, cancellationToken).ConfigureAwait(false);
            await failureReportOutput.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        failure.Throw();
    }
}

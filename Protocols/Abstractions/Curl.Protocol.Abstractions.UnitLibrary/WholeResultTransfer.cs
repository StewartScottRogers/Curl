namespace Curl.Protocol.Abstractions;

/// <summary>
/// Runs a transfer of a scheme that can only deliver a whole result, such as a message or a reply: it refuses
/// <c>-r</c>/<c>--range</c> and <c>-C</c>/<c>--continue-at</c> with exit 4 before anything is sent, and ends with exit 63
/// when the result would pass <c>--max-filesize</c>, so none of the three is silently ignored (EXT-246, ADR-1765).
/// </summary>
public static class WholeResultTransfer
{
    /// <summary>The error message of a transfer that <c>--max-filesize</c> ended.</summary>
    public const string MaxFileSizeExceeded = "Maximum file size exceeded";

    /// <summary>
    /// Runs <paramref name="transfer"/>, giving it the output to write to. Without <c>--max-filesize</c> that is the
    /// transfer's own output; with it, one that refuses, unwritten, the write that would take the total past the limit,
    /// by throwing an <see cref="IOException"/>, so a handler that acknowledges messages does not acknowledge that one.
    /// </summary>
    /// <param name="context">The transfer, whose <c>-r</c>, <c>-C</c> and <c>--max-filesize</c> are read.</param>
    /// <param name="transfer">The transfer itself, writing what it receives to the stream it is given.</param>
    /// <returns>The transfer's result, the refusal of <c>-r</c> or <c>-C</c>, or the exit 63 failure.</returns>
    public static async ValueTask<TransferResult> RunAsync(ITransferContext context, Func<Stream, ValueTask<TransferResult>> transfer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transfer);
        if (PartialResultOptionOf(context) is { } option)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support {option}; it transfers only whole results");
        }

        return context.MaxFileSize is > 0 and long limit
            ? await RunWithinAsync(new LimitedOutput(context.Output, limit), transfer).ConfigureAwait(false)
            : await transfer(context.Output).ConfigureAwait(false);
    }

    private static string? PartialResultOptionOf(ITransferContext context)
    {
        if (context.RangeText is not null || context.Range is not null)
        {
            return "-r/--range";
        }

        // A resume from offset 0 asks for all of it.
        return context.ResumeUploadFromUnknownOffset || context.ResumeFrom.GetValueOrDefault() != 0 ? "-C/--continue-at" : null;
    }

    // A handler may report the refused write as its own failure, or let it through in any exception: either way the limit is the cause.
    private static async ValueTask<TransferResult> RunWithinAsync(LimitedOutput output, Func<Stream, ValueTask<TransferResult>> transfer)
    {
        try
        {
            TransferResult result = await transfer(output).ConfigureAwait(false);
            return output.IsLimitPassed
                ? TransferResult.Failure(CurlExitCode.FilesizeExceeded, MaxFileSizeExceeded, output.BytesWritten) with { Report = result.Report }
                : result;
        }
        catch (Exception) when (output.IsLimitPassed)
        {
            return TransferResult.Failure(CurlExitCode.FilesizeExceeded, MaxFileSizeExceeded, output.BytesWritten);
        }
    }

    // A write-only pass-through holding the output to the limit. FlushAsync is forwarded, so OutputDeliveryConfirmation and UnrepeatableOutput still reach the output.
    private sealed class LimitedOutput(Stream destination, long limit) : Stream
    {
        public long BytesWritten { get; private set; }

        public bool IsLimitPassed { get; private set; }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException("A limited output has no length.");

        public override long Position
        {
            get => throw new NotSupportedException("A limited output cannot seek.");
            set => throw new NotSupportedException("A limited output cannot seek.");
        }

        public override void Flush() => destination.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => destination.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("A limited output is write-only.");

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("A limited output cannot seek.");

        public override void SetLength(long value) => throw new NotSupportedException("A limited output cannot be resized.");

        public override void Write(byte[] buffer, int offset, int count)
        {
            Admit(count);
            destination.Write(buffer, offset, count);
            BytesWritten += count;
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Admit(buffer.Length);
            await destination.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
            BytesWritten += buffer.Length;
        }

        private void Admit(int count)
        {
            if (count > limit - BytesWritten)
            {
                IsLimitPassed = true;
                throw new IOException(MaxFileSizeExceeded);
            }
        }
    }
}

namespace Curl.Engine;

/// <summary>
/// The body output as <c>-i</c> and <c>-I</c> write a response's header lines to it. curl 8.24.0's header callback
/// ignores a header line's failed write, so the head is still shown and counted whole, and the transfer fails at its body
/// or when the output is closed. The output learns which writes these are from <see cref="IsWriting" />, and remembers
/// their failure in place of throwing (measured with a full disk, BL-7533).
/// </summary>
/// <param name="bodyOutput">The transfer's body output, which is neither flushed nor closed here.</param>
/// <remarks>
/// As with <c>UnrepeatableOutput</c>, the mark travels with the asynchronous flow of the write, so every stream wrapped
/// around the output passes it on by forwarding the write alone. An output that cannot be opened still throws: curl ends
/// the transfer at the first header line then.
/// </remarks>
internal sealed class IncludedHeaderLineStream(Stream bodyOutput) : Stream
{
    private static readonly AsyncLocal<bool> Writing = new();

    /// <summary>Gets a value indicating whether the write now running is of a header line, whose failure curl ignores.</summary>
    public static bool IsWriting => Writing.Value;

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

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        Writing.Value = true;
        try
        {
            bodyOutput.Write(buffer, offset, count);
        }
        finally
        {
            Writing.Value = false;
        }
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        // An async method restores the caller's value when it returns, so the mark ends with this write.
        Writing.Value = true;
        await bodyOutput.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
    }
}

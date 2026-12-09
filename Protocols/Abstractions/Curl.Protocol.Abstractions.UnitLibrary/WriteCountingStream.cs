namespace Curl.Protocol.Abstractions;

/// <summary>
/// A write-only pass-through over a transfer's output that counts the bytes that reached it, so a handler can report them
/// as a failed transfer's <see cref="TransferResult.BytesTransferred"/> (curl's <c>%{size_download}</c>) whatever stopped the
/// transfer: a download spooled until its hash checks out has written nothing, one that streams has written what arrived.
/// </summary>
/// <param name="destination">The output the bytes go to; left open when this stream is disposed.</param>
public sealed class WriteCountingStream(Stream destination) : Stream
{
    /// <summary>Gets the number of bytes written to the output so far.</summary>
    public long BytesWritten { get; private set; }

    /// <inheritdoc/>
    public override bool CanRead => false;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => true;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException("A counted output has no length.");

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException("A counted output cannot seek.");
        set => throw new NotSupportedException("A counted output cannot seek.");
    }

    /// <inheritdoc/>
    public override void Flush() => destination.Flush();

    /// <inheritdoc/>
    public override Task FlushAsync(CancellationToken cancellationToken) => destination.FlushAsync(cancellationToken);

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("A counted output is write-only.");

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("A counted output cannot seek.");

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException("A counted output cannot be resized.");

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        destination.Write(buffer, offset, count);
        BytesWritten += count;
    }

    /// <inheritdoc/>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await destination.WriteAsync(buffer, cancellationToken);
        BytesWritten += buffer.Length;
    }
}

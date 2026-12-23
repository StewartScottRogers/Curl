namespace Curl.Core.Multipart;

/// <summary>
/// A named pipe read as C's <c>fread</c> reads it for curl: each read goes on until the buffer is full or the
/// pipe ends, and <see cref="IsAtItsEnd" /> then says so, letting <see cref="ConcatenatedReadStream" /> fill the
/// rest of the same buffer with what follows, so a chunked body's chunks break where curl 8.24.0's do (ADR-1774).
/// </summary>
internal sealed class FillingPipeReadStream(Stream pipe) : Stream
{
    /// <summary>Gets a value indicating whether a read has found the pipe's end.</summary>
    internal bool IsAtItsEnd { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        int filled = 0;
        while (filled < buffer.Length && !IsAtItsEnd)
        {
            int read = pipe.Read(buffer[filled..]);
            IsAtItsEnd = read == 0;
            filled += read;
        }

        return filled;
    }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int filled = 0;
        while (filled < buffer.Length && !IsAtItsEnd)
        {
            int read = await pipe.ReadAsync(buffer[filled..], cancellationToken).ConfigureAwait(false);
            IsAtItsEnd = read == 0;
            filled += read;
        }

        return filled;
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        pipe.Dispose();
        base.Dispose(disposing);
    }
}

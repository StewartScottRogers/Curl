namespace Curl.Engine;

/// <summary>
/// The body output of an extended protocol's transfer: every call passes to
/// <paramref name="inner" />, and the first write of at least one byte is stamped on
/// <paramref name="timeProvider" />, the source of <c>%{time_starttransfer}</c> for a handler
/// that times nothing itself (ADR-1478). The stream belongs to the caller and is not closed here.
/// </summary>
/// <param name="inner">The transfer's body output.</param>
/// <param name="timeProvider">The transfer's clock.</param>
internal sealed class FirstWriteStampingStream(Stream inner, TimeProvider timeProvider) : Stream
{
    /// <summary>Gets the timestamp of the first write of at least one byte, or <see langword="null" /> when nothing was written.</summary>
    internal long? FirstWriteAt { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => inner.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => inner.CanWrite;

    /// <inheritdoc />
    public override long Length => inner.Length;

    /// <inheritdoc />
    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    /// <inheritdoc />
    public override void Flush() => inner.Flush();

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    /// <inheritdoc />
    public override void SetLength(long value) => inner.SetLength(value);

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        Stamp(count);
        inner.Write(buffer, offset, count);
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Stamp(buffer.Length);
        return inner.WriteAsync(buffer, cancellationToken);
    }

    private void Stamp(int count)
    {
        if (count > 0)
        {
            FirstWriteAt ??= timeProvider.GetTimestamp();
        }
    }
}

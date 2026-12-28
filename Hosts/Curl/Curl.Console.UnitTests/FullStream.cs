namespace Curl.Console;

/// <summary>An open output on a disk that is full after <see cref="AcceptedWrites" /> writes.</summary>
internal sealed class FullStream : MemoryStream
{
    /// <summary>Gets or sets how many more writes the disk has room for.</summary>
    public int AcceptedWrites { get; set; }

    /// <summary>Gets or sets a value indicating whether the output is no regular file, so it cannot be cut back.</summary>
    public bool RefusesSetLength { get; set; }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        if (RefusesSetLength)
        {
            throw new IOException("Invalid argument");
        }

        base.SetLength(value);
    }

    /// <inheritdoc />
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (AcceptedWrites-- <= 0)
        {
            throw new IOException("No space left on device");
        }

        base.Write(buffer.ToArray(), 0, buffer.Length);
    }

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        ValueTask.FromException(new IOException("No space left on device"));
}

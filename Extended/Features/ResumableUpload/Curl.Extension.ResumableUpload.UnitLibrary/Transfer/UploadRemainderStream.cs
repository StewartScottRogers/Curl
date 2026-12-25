namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// A read-only window over a seekable upload from an offset to its end, or to a given earlier byte: one request's content, read from the upload
/// only as the transfer reads it, so nothing of it is held in memory. Disposing it leaves the upload open.
/// </summary>
internal sealed class UploadRemainderStream : Stream
{
    private readonly Stream upload;
    private readonly long start;
    private readonly long? end;

    /// <summary>Initializes a new instance of the <see cref="UploadRemainderStream" /> class and moves <paramref name="upload" /> to <paramref name="start" />.</summary>
    /// <param name="upload">The whole upload, seekable.</param>
    /// <param name="start">Where in <paramref name="upload" /> the window starts, at most its length.</param>
    /// <param name="end">Where in <paramref name="upload" /> the window ends; <see langword="null" /> for the upload's end.</param>
    public UploadRemainderStream(Stream upload, long start, long? end = null)
    {
        this.end = end;
        this.upload = upload;
        this.start = start;
        upload.Position = start;
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => true;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => (end ?? upload.Length) - start;

    /// <inheritdoc />
    public override long Position
    {
        get => upload.Position - start;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            upload.Position = start + value;
        }
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => upload.Read(buffer, offset, Within(count));

    /// <inheritdoc />
    public override int Read(Span<byte> buffer) => upload.Read(buffer[..Within(buffer.Length)]);

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        upload.ReadAsync(buffer, offset, Within(count), cancellationToken);

    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        upload.ReadAsync(buffer[..Within(buffer.Length)], cancellationToken);

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = offset + origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            _ => Length,
        };
        return Position;
    }

    // A read never passes the window's end.
    private int Within(int count) => end is { } stop ? (int)Math.Clamp(stop - upload.Position, 0, count) : count;

    /// <summary>Does nothing: the window is never written.</summary>
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

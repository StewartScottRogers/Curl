namespace Curl.Core.FileSystem;

/// <summary>
/// The stream of a <see cref="Curl.Protocol.Abstractions.FileWriteMode.Append" /> open: every
/// write to a seekable file goes to the end the file has at that moment, as curl's
/// <c>fopen</c> <c>"ab"</c> does, so streams sharing one file lose none of each other's writes
/// (ADR-1520). One lock, shared by every instance, holds the seek and its write together;
/// another process may still write between them, as it may under the Windows C runtime. A
/// stream that cannot seek is written as it is.
/// </summary>
internal sealed class EndAppendingStream : Stream
{
    private static readonly Lock SeekAndWrite = new();

    private readonly Stream file;

    /// <summary>
    /// Initializes a new instance of the <see cref="EndAppendingStream" /> class over
    /// <paramref name="file" />, positioned at its end when it can seek.
    /// </summary>
    /// <param name="file">
    /// The open file, which this stream then owns. It must not buffer writes, or a write could
    /// reach the file after the end it was positioned at has moved.
    /// </param>
    internal EndAppendingStream(Stream file)
    {
        this.file = file;
        if (file.CanSeek)
        {
            file.Seek(0, SeekOrigin.End);
        }
    }

    /// <inheritdoc />
    public override bool CanRead => false;

    /// <inheritdoc />
    public override bool CanSeek => file.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => file.CanWrite;

    /// <inheritdoc />
    public override long Length => file.Length;

    /// <inheritdoc />
    /// <remarks>The next write moves it to the end again.</remarks>
    public override long Position
    {
        get => file.Position;
        set => file.Position = value;
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => file.Seek(offset, origin);

    /// <inheritdoc />
    public override void SetLength(long value) => file.SetLength(value);

    /// <inheritdoc />
    public override void Flush() => file.Flush();

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) => file.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (!file.CanSeek)
        {
            file.Write(buffer);
            return;
        }

        lock (SeekAndWrite)
        {
            file.Seek(0, SeekOrigin.End);
            file.Write(buffer);
        }
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    /// <remarks>A seekable file is written before this returns, so the lock covers the write.</remarks>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!file.CanSeek)
        {
            return file.WriteAsync(buffer, cancellationToken);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled(cancellationToken);
        }

        Write(buffer.Span);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await file.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            file.Dispose();
        }

        base.Dispose(disposing);
    }
}

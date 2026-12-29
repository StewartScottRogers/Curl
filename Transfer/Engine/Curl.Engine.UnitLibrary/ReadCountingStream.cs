using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The upload stream of an extended protocol's transfer when it cannot seek (standard input, <c>-T -</c>):
/// every call passes to <paramref name="inner" />, and the bytes read are counted, so the transfer's
/// <c>%{size_upload}</c> is what the handler took from it, as a seekable file's position gives (EXT-139).
/// The stream belongs to the caller and is not closed here.
/// </summary>
/// <param name="inner">The transfer's upload stream.</param>
internal class ReadCountingStream(Stream inner) : Stream, IRewindableUpload
{
    /// <summary>Gets a value indicating whether the counted upload can go back to its start.</summary>
    public bool CanRewind => inner is not IRewindableUpload { CanRewind: false };

    // Virtual so that the rewindable wrapper answers for its rewinder.
    /// <inheritdoc />
    public virtual bool HasBeenRead => inner is IRewindableUpload { HasBeenRead: true };

    /// <inheritdoc />
    public bool BlocksWhileRead => inner is IRewindableUpload { BlocksWhileRead: true };

    /// <inheritdoc />
    public bool WaitsInReadThatMaxTimeAborts => inner is IRewindableUpload { WaitsInReadThatMaxTimeAborts: true };

    /// <summary>Wraps <paramref name="upload" />, keeping it rewindable when it is.</summary>
    internal static ReadCountingStream Over(Stream upload) =>
        upload is IUploadRewinder rewinder ? new RewindableReadCountingStream(upload, rewinder) : new ReadCountingStream(upload);

    /// <summary>Gets the number of bytes read from the stream so far.</summary>
    internal long BytesRead { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => inner.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => false;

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
    public override int Read(byte[] buffer, int offset, int count) => Counted(inner.Read(buffer, offset, count));

    /// <inheritdoc />
    public override int Read(Span<byte> buffer) => Counted(inner.Read(buffer));

    /// <inheritdoc />
    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        Counted(await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false));

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Counted(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int Counted(int read)
    {
        BytesRead += read;
        return read;
    }
}

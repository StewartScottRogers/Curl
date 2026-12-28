using System.Globalization;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// An upload read to the length it had when the transfer started (ADR-2004): bytes added to its source later are not read, and a
/// source that ends before that length, as a file truncated during the transfer does, fails the read with an
/// <see cref="IOException" /> and sets <see cref="Shortfall" />, so that what was read cannot pass for the whole upload.
/// </summary>
/// <remarks>The source stays its owner's: disposing this stream leaves it open.</remarks>
public sealed class StartLengthUploadStream : Stream
{
    private readonly Stream _source;
    private readonly long _start;
    private readonly long _end;

    private StartLengthUploadStream(Stream source)
    {
        _source = source;
        _start = source.Position;
        _end = source.Length;
    }

    /// <summary>
    /// Gets curl's message, <c>client read function EOF fail, only X/Y of needed bytes read</c>, once the source ended before its
    /// length; <see langword="null" /> until then.
    /// </summary>
    public string? Shortfall { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => true;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <summary>Gets the length the source had when the transfer started.</summary>
    public override long Length => _end;

    /// <inheritdoc />
    public override long Position
    {
        get => _source.Position;
        set => _source.Position = value;
    }

    /// <summary>
    /// Holds <paramref name="upload" /> to its length now, or gives <see langword="null" /> when it has none to hold it to: no
    /// upload, one that cannot seek (<c>-T -</c>), or one with nothing left to read, as Linux says of the files of <c>/proc</c>.
    /// </summary>
    /// <param name="upload">The upload, at the position the transfer starts from.</param>
    /// <returns>The held upload, or <see langword="null" />.</returns>
    public static StartLengthUploadStream? Around(Stream? upload) =>
        upload is { CanSeek: true } && upload.Length > upload.Position ? new StartLengthUploadStream(upload) : null;

    /// <summary>Gives the path of the file <paramref name="upload" /> reads, itself or through this class.</summary>
    /// <param name="upload">The transfer's upload.</param>
    /// <returns>The path, or <see langword="null" /> when the upload is not a file.</returns>
    public static string? FilePathOf(Stream? upload) =>
        ((upload as StartLengthUploadStream)?._source ?? upload) is FileStream { Name: var path } ? path : null;

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        int wanted = Wanted(count);
        return Checked(wanted, _source.Read(buffer, offset, wanted));
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int wanted = Wanted(buffer.Length);
        return Checked(wanted, await _source.ReadAsync(buffer[..wanted], cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) =>
        origin == SeekOrigin.End ? _source.Seek(_end + offset, SeekOrigin.Begin) : _source.Seek(offset, origin);

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException("An upload is read-only.");

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("An upload is read-only.");

    private int Wanted(int count) => (int)Math.Clamp(_end - _source.Position, 0, count);

    private int Checked(int wanted, int read)
    {
        if (read > 0 || wanted == 0)
        {
            return read;
        }

        Shortfall = string.Create(CultureInfo.InvariantCulture, $"client read function EOF fail, only {_source.Position - _start}/{_end - _start} of needed bytes read");
        throw new IOException(Shortfall);
    }
}

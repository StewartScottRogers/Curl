namespace Curl.Protocol.Abstractions;

/// <summary>
/// Reads an upload with every line feed not already after a carriage return turned into a
/// carriage-return line-feed pair, for <c>--crlf</c>
/// (<see cref="ITransferContext.ConvertLineEndings" />) on the protocols that send the
/// source in blocks of their own, such as SFTP and TFTP.
/// </summary>
/// <remarks>
/// The byte before is remembered between reads, so a carriage return ending one read of the
/// source and a line feed starting the next are one pair, and <c>a\r\nb</c> passes
/// unchanged. The converted length is not known before it is sent, so this stream cannot
/// seek and has no length. Disposing it leaves <paramref name="source" /> open.
/// </remarks>
/// <param name="source">The upload as given.</param>
public sealed class CrlfUploadStream(Stream source) : Stream
{
    private const int SourceReadSize = 16 * 1024;

    private const byte CarriageReturn = (byte)'\r';

    private const byte LineFeed = (byte)'\n';

    private readonly byte[] sourceBlock = new byte[SourceReadSize];

    /// <summary>Holds one converted source read, which doubles at most.</summary>
    private readonly byte[] convertedBlock = new byte[SourceReadSize * 2];

    private int convertedLength;

    private int convertedGiven;

    private bool previousWasCarriageReturn;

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
    public override int Read(byte[] buffer, int offset, int count) =>
        ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    /// <remarks>Gives what is left of the last converted read, reading and converting the source again when none is.</remarks>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        if (convertedGiven == convertedLength && !await ConvertNextSourceReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return 0;
        }

        int given = Math.Min(buffer.Length, convertedLength - convertedGiven);
        convertedBlock.AsSpan(convertedGiven, given).CopyTo(buffer.Span);
        convertedGiven += given;
        return given;
    }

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

    /// <summary>Reads the source once and converts what it gave into the converted block.</summary>
    /// <returns><see langword="false" /> when the source has ended.</returns>
    private async ValueTask<bool> ConvertNextSourceReadAsync(CancellationToken cancellationToken)
    {
        int read = await source.ReadAsync(sourceBlock, cancellationToken).ConfigureAwait(false);
        convertedLength = 0;
        convertedGiven = 0;
        foreach (byte value in sourceBlock.AsSpan(0, read))
        {
            if (value == LineFeed && !previousWasCarriageReturn)
            {
                convertedBlock[convertedLength++] = CarriageReturn;
            }

            convertedBlock[convertedLength++] = value;
            previousWasCarriageReturn = value == CarriageReturn;
        }

        return read > 0;
    }
}

using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// Reads an upload to the length it had when the transfer started (ADR-2004), as curl does for a <c>-T</c> file over HTTP: a
/// source that ends before that length, as a file truncated during the transfer does, fails with exit 26
/// (<see cref="CurlExitCode.ReadError" />) and curl's message, and bytes added after the start are not read. A source with no
/// length (<c>-T -</c>), or a length of zero, as Linux gives for the files of <c>/proc</c>, is read to its end.
/// </summary>
/// <param name="upload">The upload, at the position the transfer starts from.</param>
/// <param name="failureOf">Makes the protocol's own exception from an exit code and its message.</param>
public sealed class StartLengthUpload(Stream upload, Func<CurlExitCode, string, Exception> failureOf)
{
    private const int CopyPieceSize = 81920;

    private long _read;

    /// <summary>Gets the bytes the upload had when the transfer started, or <see langword="null" /> when it is read to its end.</summary>
    public long? Length { get; } = upload.CanSeek && upload.Length > upload.Position ? upload.Length - upload.Position : null;

    /// <summary>Reads the next <paramref name="size" /> bytes, fewer only at the upload's end.</summary>
    /// <param name="size">The most bytes to read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The bytes read; none at the end.</returns>
    /// <exception cref="Exception">The protocol's own, with exit 26, when the upload ended before its <see cref="Length" />.</exception>
    public async ValueTask<byte[]> ReadPieceAsync(int size, CancellationToken cancellationToken)
    {
        byte[] piece = new byte[Length is { } length ? (int)Math.Min(size, length - _read) : size];
        int read = await upload.ReadAtLeastAsync(piece, piece.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        _read += read;
        return Length is { } needed && read < piece.Length
            ? throw failureOf(CurlExitCode.ReadError, string.Create(CultureInfo.InvariantCulture, $"client read function EOF fail, only {_read}/{needed} of needed bytes read"))
            : piece[..read];
    }

    /// <summary>Reads everything that is left of the upload.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The bytes read.</returns>
    /// <exception cref="Exception">The protocol's own, with exit 26, when the upload ended before its <see cref="Length" />.</exception>
    public async ValueTask<byte[]> ReadToEndAsync(CancellationToken cancellationToken)
    {
        using MemoryStream whole = new();
        for (byte[] piece = await ReadPieceAsync(CopyPieceSize, cancellationToken).ConfigureAwait(false); piece.Length > 0; piece = await ReadPieceAsync(CopyPieceSize, cancellationToken).ConfigureAwait(false))
        {
            whole.Write(piece);
        }

        return whole.ToArray();
    }
}

using System.Buffers.Binary;

namespace Curl.Networking;

/// <summary>
/// Follows the TLS records in the byte stream a connection receives, however the stream is cut into reads, and
/// tells where the record the stream is in ends, so <see cref="ConnectionStream" /> can end a read there (STD-530).
/// </summary>
internal sealed class TlsRecordBoundaryFinder
{
    private const int HeaderLength = 5;

    private const byte ApplicationDataContentType = 23;

    private readonly byte[] _header = new byte[HeaderLength];

    private int _headerBytes;

    private int _bodyBytesLeft;

    /// <summary>Takes the next bytes of the stream, up to the end of the record it is in.</summary>
    /// <param name="bytes">The next bytes received.</param>
    /// <returns>How many were taken: up to and with the record's last byte, or all of them when the record does not end in them.</returns>
    internal int TakeToRecordEnd(ReadOnlySpan<byte> bytes)
    {
        var headerTaken = Math.Min(HeaderLength - _headerBytes, bytes.Length);
        if (headerTaken > 0)
        {
            bytes[..headerTaken].CopyTo(_header.AsSpan(_headerBytes));
            _headerBytes += headerTaken;
            _bodyBytesLeft = _headerBytes == HeaderLength ? BodyLength(_header) : 0;
        }

        var bodyTaken = Math.Min(_bodyBytesLeft, bytes.Length - headerTaken);
        _bodyBytesLeft -= bodyTaken;
        if (_headerBytes == HeaderLength && _bodyBytesLeft == 0)
        {
            _headerBytes = 0;
        }

        return headerTaken + bodyTaken;
    }

    /// <summary>Decides whether bytes that begin at a record's first byte hold all of a record of content type <c>application_data</c>.</summary>
    /// <param name="bytes">The bytes, from a record's first.</param>
    /// <returns><see langword="true" /> when the first record is whole and application data, which in TLS 1.3 an encrypted alert or ticket also is outwardly.</returns>
    internal static bool StartsWithWholeApplicationDataRecord(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= HeaderLength && bytes[0] == ApplicationDataContentType && bytes.Length - HeaderLength >= BodyLength(bytes);

    private static int BodyLength(ReadOnlySpan<byte> header) => BinaryPrimitives.ReadUInt16BigEndian(header[3..]);
}

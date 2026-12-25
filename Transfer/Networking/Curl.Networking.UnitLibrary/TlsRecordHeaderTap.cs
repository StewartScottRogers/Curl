using System.Buffers.Binary;

namespace Curl.Networking;

/// <summary>
/// Finds the five-byte header of every TLS record in one direction of a connection's byte stream, however the
/// stream is cut into reads or writes, and hands each to <paramref name="headerFound" />: curl's OpenSSL build
/// passes each record header to its message callback, which <c>-v</c> shows as <c>} [5 bytes data]</c> or
/// <c>{ [5 bytes data]</c> (measured with curl 8.23.0, STD-450, BL-6710).
/// </summary>
/// <param name="headerFound">Called with a copy of each header, as soon as its fifth byte passes.</param>
internal sealed class TlsRecordHeaderTap(Action<byte[]> headerFound)
{
    private const int HeaderLength = 5;

    private readonly byte[] _header = new byte[HeaderLength];

    private int _headerBytes;

    private int _bodyBytesLeft;

    /// <summary>Takes the next bytes of the direction's stream.</summary>
    /// <param name="bytes">The bytes, in the order they pass.</param>
    internal void Observe(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            bytes = _bodyBytesLeft > 0 ? SkipBody(bytes) : TakeHeader(bytes);
        }
    }

    private ReadOnlySpan<byte> SkipBody(ReadOnlySpan<byte> bytes)
    {
        var skipped = Math.Min(_bodyBytesLeft, bytes.Length);
        _bodyBytesLeft -= skipped;
        return bytes[skipped..];
    }

    private ReadOnlySpan<byte> TakeHeader(ReadOnlySpan<byte> bytes)
    {
        var taken = Math.Min(HeaderLength - _headerBytes, bytes.Length);
        bytes[..taken].CopyTo(_header.AsSpan(_headerBytes));
        _headerBytes += taken;
        if (_headerBytes == HeaderLength)
        {
            _headerBytes = 0;
            _bodyBytesLeft = BinaryPrimitives.ReadUInt16BigEndian(_header.AsSpan(3));
            headerFound(_header.ToArray());
        }

        return bytes[taken..];
    }
}

using System.Buffers.Binary;

namespace Curl.Tls;

/// <summary>
/// Reads whole TLS records, header included, off a transport. It keeps the part of a record that has arrived when a read is
/// cancelled, and the next read goes on from there: the QUIC receive loop cancels a read of a tunnel whenever one of its timers
/// is due, and a lost part would have the next read start inside a record (BL-7336).
/// </summary>
internal sealed class TlsRecordReader(Stream transport)
{
    /// <summary>The length of a record's header: type, version and length.</summary>
    public const int HeaderLength = 5;

    // The header until it is whole, then the header with room for the body.
    private byte[] record = new byte[HeaderLength];
    private int arrived;

    /// <summary>Gets a value indicating whether the transport ended inside a record, rather than between two.</summary>
    public bool EndedInsideRecord { get; private set; }

    /// <summary>Reads the next record, or the rest of the one a cancelled read left. Returns <see langword="null" /> when the transport ends.</summary>
    /// <param name="refuseHeader">Throws when the record's header is one the connection must not read past.</param>
    /// <param name="cancellationToken">Cancels the read, which loses nothing.</param>
    /// <returns>The whole record, or <see langword="null" />.</returns>
    public async Task<byte[]?> ReadAsync(Action<byte[]> refuseHeader, CancellationToken cancellationToken)
    {
        if (!await FillAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        if (record.Length == HeaderLength)
        {
            refuseHeader(record);
            Array.Resize(ref record, HeaderLength + BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(3)));
            if (!await FillAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }
        }

        byte[] whole = record;
        record = new byte[HeaderLength];
        arrived = 0;
        return whole;
    }

    private async Task<bool> FillAsync(CancellationToken cancellationToken)
    {
        while (arrived < record.Length)
        {
            int read = await transport.ReadAsync(record.AsMemory(arrived), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                EndedInsideRecord = arrived > 0;
                return false;
            }

            arrived += read;
        }

        return true;
    }
}

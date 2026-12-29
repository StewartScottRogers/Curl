using System.Buffers.Binary;

using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Wire;

/// <summary>
/// CRC-32C (Castagnoli, reflected polynomial <c>0x82F63B78</c>), the checksum a record batch carries ("Record Batch":
/// "The CRC is the CRC32-C ... covering the data from the attributes to the end of the batch"). The table walk is the
/// shared <see cref="Crc32Checksum" /> (BL-6755), which an extension may reference; this only reads its four bytes as a number.
/// </summary>
internal static class Crc32C
{
    /// <summary>Gives the CRC-32C of <paramref name="bytes"/>.</summary>
    internal static uint Compute(ReadOnlySpan<byte> bytes)
    {
        Crc32Checksum checksum = new(Crc32Checksum.CastagnoliPolynomial);
        checksum.Append(bytes);
        return BinaryPrimitives.ReadUInt32BigEndian(checksum.CurrentChecksum());
    }
}

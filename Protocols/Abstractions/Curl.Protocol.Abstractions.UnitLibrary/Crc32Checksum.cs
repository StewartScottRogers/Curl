namespace Curl.Protocol.Abstractions;

/// <summary>
/// A cyclic redundancy check of 32 bits worked out a block at a time, in the reflected form both CRC-32 (ISO 3309, the
/// polynomial <c>0xEDB88320</c>) and CRC-32C (Castagnoli, <c>0x82F63B78</c>) use, as storage services declare them.
/// </summary>
public sealed class Crc32Checksum
{
    /// <summary>The reflected polynomial of CRC-32 (ISO 3309).</summary>
    public const uint Iso3309Polynomial = 0xEDB88320;

    /// <summary>The reflected polynomial of CRC-32C (Castagnoli).</summary>
    public const uint CastagnoliPolynomial = 0x82F63B78;

    private readonly uint[] table = new uint[256];

    private uint register = uint.MaxValue;

    /// <summary>Initializes a new instance of the <see cref="Crc32Checksum"/> class.</summary>
    /// <param name="polynomial">The reflected polynomial, <see cref="Iso3309Polynomial"/> or <see cref="CastagnoliPolynomial"/>.</param>
    public Crc32Checksum(uint polynomial)
    {
        for (uint index = 0; index < table.Length; index++)
        {
            uint entry = index;
            for (int bit = 0; bit < 8; bit++)
            {
                entry = (entry & 1) == 0 ? entry >> 1 : (entry >> 1) ^ polynomial;
            }

            table[index] = entry;
        }
    }

    /// <summary>Adds <paramref name="block"/> to the bytes the checksum covers.</summary>
    /// <param name="block">The next bytes.</param>
    public void Append(ReadOnlySpan<byte> block)
    {
        foreach (byte value in block)
        {
            register = table[(register ^ value) & 0xFF] ^ (register >> 8);
        }
    }

    /// <summary>Gives the checksum of every byte appended so far, as the four bytes a service declares, most significant first.</summary>
    /// <returns>The four checksum bytes.</returns>
    public byte[] CurrentChecksum()
    {
        uint value = ~register;
        return [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
    }
}

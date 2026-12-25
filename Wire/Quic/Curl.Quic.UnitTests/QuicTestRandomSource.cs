using Curl.Cryptography;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// Randomness that is the same on every run: each byte asked for is the next value of a
/// counter from <see cref="FirstByte" />, and the X25519 and X25519MLKEM768 key shares have fixed private keys,
/// so the client's first Initial datagrams can be pinned.
/// </summary>
internal sealed class QuicTestRandomSource : ITlsRandomSource
{
    private byte next;

    /// <summary>Gets the first byte handed out.</summary>
    public byte FirstByte { get; init; }

    /// <summary>Gets how many bytes have been handed out.</summary>
    public int BytesHandedOut { get; private set; }

    public void Fill(Span<byte> destination)
    {
        for (var index = 0; index < destination.Length; index++)
        {
            destination[index] = (byte)(FirstByte + next++);
        }

        BytesHandedOut += destination.Length;
    }

    public Tls13KeyShare CreateKeyShare(ushort group)
    {
        if (group == TlsNamedGroup.X25519MlKem768)
        {
            return new X25519MlKem768KeyShare(MlKem.GenerateKey(MlKemParameterSet.MlKem768, FixedKey(0x60), FixedKey(0x80)), FixedKey(0xa0));
        }

        Assert.AreEqual(TlsNamedGroup.X25519, group);
        return new X25519KeyShare(FixedKey(0x40));
    }

    private static byte[] FixedKey(int firstValue) => [.. Enumerable.Range(firstValue, 32).Select(value => (byte)value)];
}

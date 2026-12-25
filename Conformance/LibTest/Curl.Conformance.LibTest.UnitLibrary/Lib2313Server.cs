namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2313.c</c>'s <c>struct t2313_ctx</c> and its server side: the program's end of a
/// <see cref="LibTestSocketPair"/>, the bytes it has read from libcurl (<c>t2313_rcv</c>, <c>rcvlen</c>) and the checks
/// of the masked frames among them (<c>t2313_next</c>).
/// </summary>
/// <param name="pair">The socket pair whose libcurl end the transfer runs on.</param>
public sealed class Lib2313Server(LibTestSocketPair pair)
{
    private readonly List<byte> received = [];

    /// <summary>Gets the socket pair.</summary>
    public LibTestSocketPair Pair { get; } = pair ?? throw new ArgumentNullException(nameof(pair));

    /// <summary>Gets how many bytes the server has read and kept, <c>ctx-&gt;rcvlen</c>.</summary>
    public int ReceivedLength => received.Count;

    /// <summary><c>ctx-&gt;rcvlen = 0</c>: forgets the bytes read so far.</summary>
    public void ForgetReceived() => received.Clear();

    /// <summary>
    /// <c>t2313_drain</c>: reads everything libcurl has sent so far. Upstream stops at its 262144-byte buffer; no run
    /// sends that much before the program forgets what it read, so every byte is kept.
    /// </summary>
    public void Drain() => received.AddRange(Pair.ServerRead());

    /// <summary>
    /// <c>t2313_next</c>: whether the next frame read, at <paramref name="offset"/>, is a final frame of
    /// <paramref name="opcode"/>, masked, carrying exactly <paramref name="data"/>; when it is, moves
    /// <paramref name="offset"/> past it.
    /// </summary>
    /// <param name="offset">Where the frame starts among the bytes read; moved past it when it matches.</param>
    /// <param name="opcode">The opcode it must have.</param>
    /// <param name="data">The payload it must carry, unmasked.</param>
    /// <returns>Whether it matched.</returns>
    public bool TryTakeFrame(ref int offset, int opcode, ReadOnlySpan<byte> data)
    {
        int available = received.Count - offset;
        if (!IsFinalMaskedHead(offset, available, opcode))
        {
            return false;
        }

        (int headLength, long length) = HeadOf(offset, available);
        if (length != data.Length || available < headLength + data.Length || !IsMaskedPayload(offset + headLength, data))
        {
            return false;
        }

        offset += headLength + data.Length;
        return true;
    }

    /// <summary>Whether at least two bytes start a final, masked frame of <paramref name="opcode"/>.</summary>
    private bool IsFinalMaskedHead(int offset, int available, int opcode) =>
        available >= 2 && received[offset] == (0x80 | opcode) && (received[offset + 1] & 0x80) != 0;

    /// <summary>The head's length, mask included, and the payload length it announces, as <c>t2313_next</c> reads them.</summary>
    private (int HeadLength, long Length) HeadOf(int offset, int available)
    {
        int length = received[offset + 1] & 0x7f;
        if (length == 126)
        {
            return (8, available < 8 ? 0 : (received[offset + 2] << 8) | received[offset + 3]);
        }

        if (length != 127)
        {
            return (6, length);
        }

        long extended = 0;
        for (int index = 2; index < 10 && available >= 14; index++)
        {
            extended = (extended << 8) | received[offset + index];
        }

        return (14, extended);
    }

    /// <summary>Whether the bytes at <paramref name="payloadStart"/>, unmasked with the four bytes before them, are <paramref name="data"/>.</summary>
    private bool IsMaskedPayload(int payloadStart, ReadOnlySpan<byte> data)
    {
        for (int index = 0; index < data.Length; index++)
        {
            if ((received[payloadStart + index] ^ received[payloadStart - 4 + (index & 3)]) != data[index])
            {
                return false;
            }
        }

        return true;
    }
}

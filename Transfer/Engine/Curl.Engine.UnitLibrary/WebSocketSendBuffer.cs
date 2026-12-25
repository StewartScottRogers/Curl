namespace Curl.Engine;

/// <summary>
/// The encoded bytes a connect-only WebSocket has still to write, as libcurl's <c>ws-&gt;sendbuf</c>: bytes are
/// appended at the back and taken from the front as the connection takes them. It counts as full once it holds
/// <see cref="Capacity" /> bytes, <c>lib/ws.c</c>'s two chunks of <see cref="ChunkSize" />; like that buffer's soft
/// limit, an append always succeeds (ADR-1653).
/// </summary>
internal sealed class WebSocketSendBuffer
{
    /// <summary><c>WS_CHUNK_SIZE</c>: below this many bytes buffered a pending control frame may be added.</summary>
    internal const int ChunkSize = 65535;

    /// <summary><c>WS_CHUNK_COUNT</c> chunks: from this many bytes buffered no more payload is encoded.</summary>
    internal const int Capacity = 2 * ChunkSize;

    private byte[] bytes = [];

    private int start;

    private int end;

    /// <summary>Gets how many bytes wait to be written.</summary>
    public int Length => end - start;

    /// <summary>Gets a value indicating whether no byte waits to be written.</summary>
    public bool IsEmpty => end == start;

    /// <summary>Gets a value indicating whether the buffer holds <see cref="Capacity" /> bytes or more.</summary>
    public bool IsFull => Length >= Capacity;

    /// <summary>Gets how many bytes have been taken out since the buffer was made, as <c>ws-&gt;sendbuf_out</c>.</summary>
    public long TakenOut { get; private set; }

    /// <summary>Gets the position just past the last byte appended, counted as <see cref="TakenOut" /> is.</summary>
    public long AppendedEnd => TakenOut + Length;

    /// <summary>Gets the bytes waiting to be written, front first.</summary>
    public ReadOnlyMemory<byte> Waiting => bytes.AsMemory(start, Length);

    /// <summary>Appends <paramref name="appended" /> at the back, making room as needed.</summary>
    /// <param name="appended">The bytes to append.</param>
    public void Append(ReadOnlySpan<byte> appended)
    {
        if (bytes.Length - end < appended.Length)
        {
            byte[] larger = new byte[Math.Max(Length + appended.Length, 2 * bytes.Length)];
            Waiting.Span.CopyTo(larger);
            end = Length;
            start = 0;
            bytes = larger;
        }

        appended.CopyTo(bytes.AsSpan(end));
        end += appended.Length;
    }

    /// <summary>Takes <paramref name="count" /> bytes from the front, as the connection took them.</summary>
    /// <param name="count">How many bytes were written.</param>
    public void TakeOut(int count)
    {
        start += count;
        TakenOut += count;
        if (start == end)
        {
            start = 0;
            end = 0;
        }
    }
}

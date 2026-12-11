using System.Buffers.Binary;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws.Fakes;

/// <summary>
/// A WebSocket echo server with back-pressure, as STD-422's raw-socket mock behaves (BL-6621): it answers the upgrade
/// request with <paramref name="head" />, then echoes every client frame's unmasked payload in one unmasked binary
/// frame of its own. When more than <paramref name="window" /> echoed bytes wait unread and no read is waiting for
/// them, the next frame resets the connection (an <see cref="IOException" />), as a server blocked in its own send
/// ends up doing. Once <paramref name="closesAfterUploading" /> frame bytes have arrived and every echoed byte has been
/// read, the server closes (reads give zero).
/// </summary>
/// <param name="head">The reply head the first reads give.</param>
/// <param name="window">How many echoed bytes may wait unread before an unread write resets the connection.</param>
/// <param name="closesAfterUploading">How many client frame bytes arrive before the server closes.</param>
internal sealed class BackPressureEchoConnection(byte[] head, int window, long closesAfterUploading) : IConnection
{
    private readonly Lock gate = new();

    private readonly Queue<byte> toClient = new(head);

    private TaskCompletionSource? waitingRead;

    private bool requestReceived;

    private long uploaded;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        TaskCompletionSource waiting;
        lock (gate)
        {
            if (toClient.Count > 0 || uploaded >= closesAfterUploading)
            {
                return Take(buffer.Span);
            }

            waiting = waitingRead = new TaskCompletionSource();
        }

        await waiting.Task.ConfigureAwait(false);
        lock (gate)
        {
            return Take(buffer.Span);
        }
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        TaskCompletionSource? reader;
        lock (gate)
        {
            if (!requestReceived)
            {
                requestReceived = true;
                return ValueTask.CompletedTask;
            }

            uploaded += buffer.Length;
            foreach (byte echoed in Echo(buffer.Span))
            {
                toClient.Enqueue(echoed);
            }

            reader = waitingRead;
            waitingRead = null;
            if (reader is null && toClient.Count > window)
            {
                throw new IOException("Connection was reset");
            }
        }

        reader?.SetResult();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The server frame that echoes one masked client frame's payload.</summary>
    private static byte[] Echo(ReadOnlySpan<byte> clientFrame)
    {
        int lengthCode = clientFrame[1] & 0x7F;
        int maskStart = lengthCode switch { 126 => 4, 127 => 10, _ => 2 };
        ReadOnlySpan<byte> mask = clientFrame.Slice(maskStart, 4);
        ReadOnlySpan<byte> masked = clientFrame[(maskStart + 4)..];
        byte[] frame = new byte[10 + masked.Length];
        frame[0] = 0x82;
        frame[1] = 127;
        BinaryPrimitives.WriteUInt64BigEndian(frame.AsSpan(2, 8), (ulong)masked.Length);
        for (int index = 0; index < masked.Length; index++)
        {
            frame[10 + index] = (byte)(masked[index] ^ mask[index % 4]);
        }

        return frame;
    }

    private int Take(Span<byte> buffer)
    {
        int count = Math.Min(buffer.Length, toClient.Count);
        for (int index = 0; index < count; index++)
        {
            buffer[index] = toClient.Dequeue();
        }

        return count;
    }
}

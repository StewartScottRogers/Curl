using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// An <see cref="IConnection" /> standing for a socket whose peer reads only when the test says: a write that does not
/// wait (<see cref="WriteWithoutBlockingAsync" />) takes at most <see cref="Room" /> bytes, which it uses up, and a
/// write that waits takes all. Reads take the chunks the test queued (<see cref="Enqueue" />), and a read with nothing
/// queued waits for the next chunk. Every write fails with <see cref="WriteFailure" /> when it is set.
/// </summary>
internal sealed class LimitedWriteConnection : IConnection
{
    private readonly Queue<byte[]> chunks = new();

    private readonly List<byte> written = [];

    private TaskCompletionSource? arrived;

    public bool IsSecure => false;

    public EndPoint? RemoteEndPoint => null;

    /// <summary>Gets or sets how many more bytes a write that does not wait may take.</summary>
    public int Room { get; set; }

    /// <summary>When set, each write fails with it.</summary>
    public IOException? WriteFailure { get; set; }

    /// <summary>Gets every byte written so far, in order.</summary>
    public byte[] Written => [.. written];

    public void Enqueue(params byte[][] queued)
    {
        foreach (byte[] chunk in queued)
        {
            chunks.Enqueue(chunk);
        }

        arrived?.TrySetResult();
    }

    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (chunks.Count == 0)
        {
            arrived = new TaskCompletionSource();
            await arrived.Task.WaitAsync(cancellationToken);
        }

        byte[] chunk = chunks.Dequeue();
        chunk.CopyTo(buffer);
        return chunk.Length;
    }

    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        written.AddRange(buffer.ToArray());
        return ValueTask.CompletedTask;
    }

    public ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        int taken = Math.Min(Room, buffer.Length);
        written.AddRange(buffer[..taken].ToArray());
        Room -= taken;
        return ValueTask.FromResult(taken);
    }

    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private void ThrowIfFailing()
    {
        if (WriteFailure is { } failure)
        {
            throw failure;
        }
    }
}

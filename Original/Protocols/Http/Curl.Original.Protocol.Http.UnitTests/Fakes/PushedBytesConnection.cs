using System.Collections.Concurrent;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>
/// An <see cref="IConnection" /> whose reads wait for the bytes a test pushes, one pushed chunk
/// per read, or as much of it as the read has room for, so a test decides when the server's bytes arrive while several HTTP/2 streams wait
/// for them (BL-717). <see cref="Close" /> ends the reads; <see cref="Fail" /> makes the next
/// read throw.
/// </summary>
/// <remarks>
/// The chunks queue in a <see cref="ConcurrentQueue{T}" /> counted by a <see cref="SemaphoreSlim" />,
/// not a <c>System.Threading.Channels</c> channel: on .NET 10.0.12 an unbounded channel can lose an
/// item written just after a waiting read is cancelled, and the test then hangs (BL-1068).
/// </remarks>
public sealed class PushedBytesConnection : IConnection
{
    private readonly ConcurrentQueue<Func<byte[]>> chunks = new();

    private readonly SemaphoreSlim chunkCount = new(0);

    private readonly MemoryStream written = new();

    private readonly Lock gate = new();

    private readonly List<TaskCompletionSource> drainedWaiters = [];

    // What is left of a chunk longer than the read that took it.
    private byte[] rest = [];

    private bool isDrained;

    private readonly List<(int Count, TaskCompletionSource Reached)> readWaiters = [];

    /// <inheritdoc />
    public bool IsSecure { get; init; }

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Gets every byte written so far.</summary>
    public byte[] Written
    {
        get
        {
            lock (gate)
            {
                return written.ToArray();
            }
        }
    }

    /// <summary>Gets how many reads have been asked for.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Waits until <paramref name="count" /> reads have been asked for.</summary>
    /// <param name="count">The number of reads.</param>
    /// <returns>A task that completes when they have.</returns>
    public Task ReadsAskedAsync(int count)
    {
        lock (gate)
        {
            TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
            readWaiters.Add((count, reached));
            SignalReads();
            return reached.Task;
        }
    }

    /// <summary>Waits until a read has taken every byte pushed and another read waits for more.</summary>
    /// <returns>A task that completes then.</returns>
    public Task DrainedAsync()
    {
        lock (gate)
        {
            TaskCompletionSource drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
            drainedWaiters.Add(drained);
            SignalDrained();
            return drained.Task;
        }
    }

    /// <summary>Makes <paramref name="bytes" /> the answer to the next read.</summary>
    /// <param name="bytes">The bytes.</param>
    public void Push(byte[] bytes) => Enqueue(() => bytes);

    /// <summary>Makes the next read return zero, the server's close.</summary>
    public void Close() => Enqueue(() => []);

    /// <summary>Makes the next read throw <paramref name="exception" />.</summary>
    /// <param name="exception">The exception.</param>
    public void Fail(Exception exception) => Enqueue(() => throw exception);

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            ReadCount++;
            SignalReads();
            if (rest.Length > 0)
            {
                return TakeRest(buffer);
            }

            isDrained = chunks.IsEmpty;
            SignalDrained();
        }


        // A wait that is cancelled takes no count, so the chunk stays queued for the next read.
        await chunkCount.WaitAsync(cancellationToken);
        chunks.TryDequeue(out Func<byte[]>? next);
        rest = next!();
        return TakeRest(buffer);
    }

    /// <summary>Gets or sets what every later write fails with, or <see langword="null" /> while writes go out.</summary>
    public Exception? WriteFailure { get; set; }

    /// <summary>Gets or sets which writes <see cref="WriteFailure" /> fails, given the bytes: every one unless set.</summary>
    public Func<ReadOnlyMemory<byte>, bool> FailsWrite { get; set; } = static _ => true;

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (WriteFailure is { } failure && FailsWrite(buffer))
        {
            return ValueTask.FromException(failure);
        }

        lock (gate)
        {
            written.Write(buffer.Span);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // Queues the answer to a read, then counts it.
    private void Enqueue(Func<byte[]> chunk)
    {
        lock (gate)
        {
            isDrained = false;
            chunks.Enqueue(chunk);
        }

        chunkCount.Release();
    }

    private int TakeRest(Memory<byte> buffer)
    {
        int count = Math.Min(rest.Length, buffer.Length);
        rest.AsSpan(0, count).CopyTo(buffer.Span);
        rest = rest[count..];
        return count;
    }

    private void SignalDrained()
    {
        if (isDrained)
        {
            drainedWaiters.ForEach(static waiter => waiter.TrySetResult());
        }
    }

    private void SignalReads()
    {
        foreach ((int count, TaskCompletionSource reached) in readWaiters.Where(waiter => waiter.Count <= ReadCount))
        {
            reached.TrySetResult();
        }
    }
}

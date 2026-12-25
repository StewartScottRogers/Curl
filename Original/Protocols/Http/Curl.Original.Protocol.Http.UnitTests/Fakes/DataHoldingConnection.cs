using System.Net;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>
/// An <see cref="IConnection" /> to an HTTP/2 peer that has stopped reading: from the first DATA frame on, a write does not
/// finish until <see cref="FinishWrites" /> or <see cref="FailWrites" /> is called, while the peer's own frames still arrive.
/// </summary>
/// <param name="peer">Gives what the peer sends and keeps the bytes whose writes finished.</param>
public sealed class DataHoldingConnection(PushedBytesConnection peer) : IConnection
{
    /// <summary>Where an HTTP/2 frame header holds the frame's type (RFC 9113 section 4.1).</summary>
    private const int FrameTypeOffset = 3;

    private readonly TaskCompletionSource dataHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Its continuations run at once, so the write has ended by the time FinishWrites or FailWrites returns.
    private readonly TaskCompletionSource writesReleased = new();

    /// <summary>Gets a task that completes once a write with DATA is held up.</summary>
    public Task DataHeld => dataHeld.Task;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Lets the write held up, and every later one, finish.</summary>
    public void FinishWrites() => writesReleased.SetResult();

    /// <summary>Makes the write held up fail with <paramref name="failure" />.</summary>
    /// <param name="failure">What the write throws.</param>
    public void FailWrites(IOException failure) => writesReleased.SetException(failure);

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => peer.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (buffer.Span[FrameTypeOffset] == (byte)Http2FrameType.Data)
        {
            dataHeld.TrySetResult();
        }

        if (DataHeld.IsCompleted)
        {
            await writesReleased.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        await peer.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws.Fakes;

/// <summary>
/// An <see cref="IConnection" /> whose server sends <paramref name="reply" /> and then goes silent until <c>-m</c>
/// runs out: the read after the reply cancels <paramref name="cancellation" /> and throws.
/// </summary>
/// <param name="reply">What the server sends before it goes silent; empty for nothing.</param>
/// <param name="cancellation">Cancelled by the read that finds the reply spent.</param>
public sealed class CancelledAfterReplyConnection(byte[] reply, CancellationTokenSource cancellation) : IConnection
{
    private int offset;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (offset == reply.Length)
        {
            await cancellation.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }

        int length = Math.Min(buffer.Length, reply.Length - offset);
        reply.AsSpan(offset, length).CopyTo(buffer.Span);
        offset += length;
        return length;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

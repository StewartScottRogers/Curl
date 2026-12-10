using Curl.Protocol.Abstractions;

namespace Curl.Quic;

/// <summary>
/// One <see cref="QuicStream" /> offered through the multiplexed-stream contract HTTP/3 uses
/// (ADR-0144, BL-721). A read waits until bytes, the FIN or the peer's RESET_STREAM have
/// arrived; a write hands the bytes to the stream, which flow control lets out as the
/// server allows, and completes once at most <see cref="MaximumUnsentLength" /> bytes wait (BL-6402).
/// </summary>
internal sealed class QuicMultiplexedStream(QuicConnection connection, QuicStream stream) : IMultiplexedStream
{
    /// <summary>The most written bytes a write leaves waiting for flow control before it holds its caller back.</summary>
    internal const long MaximumUnsentLength = 64 * 1024;

    /// <inheritdoc />
    public long StreamId => (long)stream.Id;

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        connection.WaitForReadAsync(stream, () => TryRead(buffer.Span), cancellationToken);

    /// <inheritdoc />
    /// <exception cref="MultiplexedStreamResetException">The peer asked the client to stop sending on this stream.</exception>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, bool endStream, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        connection.Change(() =>
        {
            ThrowIfPeerStoppedSending();
            stream.Write(buffer.Span, endStream);
        });
        if (endStream)
        {
            return;
        }

        // Back-pressure (BL-6402): a write that leaves more than MaximumUnsentLength bytes waiting for flow
        // control holds its caller until they go out or the peer's STOP_SENDING arrives, so a caller that
        // writes a large body finds out that the server has answered and stopped reading it.
        await connection.WaitForAsync(() => stream.UnsentLength <= MaximumUnsentLength || stream.PeerStopSendingErrorCode is not null ? true : (bool?)null, cancellationToken).ConfigureAwait(false);
        connection.Change(ThrowIfPeerStoppedSending);
    }

    /// <inheritdoc />
    public void Abort(long applicationErrorCode) => connection.Change(() => stream.Abort((ulong)applicationErrorCode));

    /// <summary>Releases nothing: the stream ends only by FIN, by <see cref="Abort" /> or with its connection.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private void ThrowIfPeerStoppedSending()
    {
        if (stream.PeerStopSendingErrorCode is { } errorCode)
        {
            throw new MultiplexedStreamResetException((long)errorCode, $"The server asked QUIC stream {stream.Id} to stop sending, with application error {errorCode}.");
        }
    }

    // Bytes, or zero at the end; a reset throws once the bytes delivered before it are read (STD-384); null while nothing has arrived.
    private int? TryRead(Span<byte> destination)
    {
        var read = stream.Read(destination);
        if (read == 0)
        {
            ThrowIfPeerReset();
        }

        return read > 0 || stream.IsReadComplete || destination.IsEmpty ? read : null;
    }

    private void ThrowIfPeerReset()
    {
        if (stream.PeerResetErrorCode is { } errorCode)
        {
            throw new MultiplexedStreamResetException((long)errorCode, $"The server reset QUIC stream {stream.Id} with application error {errorCode}.");
        }
    }
}

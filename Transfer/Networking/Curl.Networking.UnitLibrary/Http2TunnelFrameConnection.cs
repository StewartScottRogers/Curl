using System.Buffers.Binary;
using System.Net;

using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The HTTP/2 proxy's connection as the tunnel's <see cref="Http2Connection" /> uses it, so that no call on that one ever
/// waits for the network: a frame is read whole by <see cref="BufferFrameAsync" /> before <see cref="ReadAsync" /> gives it
/// out, and <see cref="WriteAsync" /> only queues, the bytes going out in order behind it. Waiting is left to the caller,
/// who can then let others send while a read is pending, and read while a send is blocked (ADR-1710).
/// </summary>
/// <remarks>
/// One caller at a time, except that <see cref="BufferFrameAsync" /> may run while others write or flush. The bytes given
/// to <see cref="WriteAsync" /> must not change afterwards; <see cref="Http2Connection" /> writes each frame from a buffer
/// of its own.
/// </remarks>
/// <param name="proxyConnection">The connection to the proxy.</param>
/// <param name="reportGoAway">Takes curl's <c>-v</c> line for each GOAWAY read; <see langword="null" /> to drop them.</param>
internal sealed class Http2TunnelFrameConnection(IConnection proxyConnection, Action<string>? reportGoAway = null) : IConnection
{
    private readonly ConnectionStream _proxyStream = new(proxyConnection);
    private ReadOnlyMemory<byte> _bufferedFrame;
    private IOException? _readFailure;
    private int _queuedAcknowledgements;

    /// <summary>Gets the sending of the bytes queued last, which completes once they and all before them have gone out, or fails.</summary>
    public Task LastSend { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public bool IsSecure => proxyConnection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => proxyConnection.RemoteEndPoint;

    /// <summary>
    /// Reads the next frame from the proxy, or what there is of it when the connection ends first; a failed read is thrown
    /// by <see cref="ReadAsync" />. Of a frame longer than this endpoint allows only the header is read, on which
    /// <see cref="Http2FrameCodec" /> refuses it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read, which loses the frame.</param>
    /// <returns>A task that completes when the frame is in.</returns>
    public async Task BufferFrameAsync(CancellationToken cancellationToken)
    {
        try
        {
            _bufferedFrame = await ReadFrameBytesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            _readFailure = failure;
        }
    }

    private async Task<ReadOnlyMemory<byte>> ReadFrameBytesAsync(CancellationToken cancellationToken)
    {
        var frame = new byte[Http2FrameCodec.HeaderLength];
        var received = await _proxyStream.ReadAtLeastAsync(frame, frame.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        var payloadLength = (frame[0] << 16) | (frame[1] << 8) | frame[2];
        if (received == frame.Length && payloadLength <= Http2FrameCodec.DefaultMaximumFrameSize)
        {
            Array.Resize(ref frame, received + payloadLength);
            received += await _proxyStream.ReadAtLeastAsync(frame.AsMemory(received), payloadLength, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        }

        ReportGoAway(frame.AsSpan(0, received));
        return frame.AsMemory(0, received);
    }

    // curl's line for a GOAWAY: the payload is the last stream id, then the error code.
    private void ReportGoAway(ReadOnlySpan<byte> frame)
    {
        const int errorOffset = Http2FrameCodec.HeaderLength + 4;
        if (frame.Length >= errorOffset + 4 && (Http2FrameType)frame[3] == Http2FrameType.GoAway)
        {
            var lastStream = BinaryPrimitives.ReadUInt32BigEndian(frame[Http2FrameCodec.HeaderLength..]) & int.MaxValue;
            reportGoAway?.Invoke($"received GOAWAY, error={BinaryPrimitives.ReadUInt32BigEndian(frame[errorOffset..])}, last_stream={lastStream}");
        }
    }

    /// <summary>Gives bytes of the frame <see cref="BufferFrameAsync" /> read, or 0 when there are no more.</summary>
    /// <param name="buffer">The destination for the bytes.</param>
    /// <param name="cancellationToken">Not used: nothing is waited for.</param>
    /// <returns>How many bytes were given.</returns>
    /// <exception cref="IOException">The proxy's connection failed.</exception>
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (_readFailure is not null)
        {
            throw _readFailure;
        }

        var count = Math.Min(buffer.Length, _bufferedFrame.Length);
        _bufferedFrame[..count].CopyTo(buffer);
        _bufferedFrame = _bufferedFrame[count..];
        return ValueTask.FromResult(count);
    }

    /// <summary>
    /// Queues <paramref name="buffer" /> behind what is still going out, and returns at once; <see cref="LastSend" /> tells
    /// how the sending went.
    /// </summary>
    /// <param name="buffer">One or more whole frames, or the connection preface.</param>
    /// <param name="cancellationToken">Cancels the sending.</param>
    /// <returns>A completed task.</returns>
    /// <exception cref="Http2ProtocolException">
    /// The proxy asked for more acknowledgements than <see cref="Http2Connection.MaximumAcknowledgementsOwed" /> without
    /// reading them: the flood nghttp2 ends a connection for.
    /// </exception>
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        var isAcknowledgement = IsAcknowledgement(buffer.Span);
        if (isAcknowledgement && Interlocked.Increment(ref _queuedAcknowledgements) > Http2Connection.MaximumAcknowledgementsOwed)
        {
            throw new Http2ProtocolException(Http2ErrorCode.EnhanceYourCalm, $"the peer left more than {Http2Connection.MaximumAcknowledgementsOwed} acknowledgements unread");
        }

        LastSend = SendAfterAsync(LastSend, buffer, isAcknowledgement, cancellationToken);
        return ValueTask.CompletedTask;
    }

    // The frame's type is its fourth byte, its flags the fifth.
    private static bool IsAcknowledgement(ReadOnlySpan<byte> frame) =>
        (Http2FrameType)frame[3] is Http2FrameType.Ping or Http2FrameType.Settings && (frame[4] & (byte)Http2FrameFlags.Acknowledgement) != 0;

    private async Task SendAfterAsync(Task previousSend, ReadOnlyMemory<byte> bytes, bool isAcknowledgement, CancellationToken cancellationToken)
    {
        await previousSend.ConfigureAwait(false);
        await proxyConnection.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        if (isAcknowledgement)
        {
            _ = Interlocked.Decrement(ref _queuedAcknowledgements);
        }
    }

    /// <summary>Flushes the proxy's connection once everything queued has gone out.</summary>
    /// <param name="cancellationToken">Cancels the flush.</param>
    /// <returns>A task that completes when it is flushed, or fails as the sending did.</returns>
    public ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        LastSend = FlushAfterAsync(LastSend, cancellationToken);
        return new ValueTask(LastSend);
    }

    private async Task FlushAfterAsync(Task previousSend, CancellationToken cancellationToken)
    {
        await previousSend.ConfigureAwait(false);
        await proxyConnection.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Disposes the proxy's connection.</summary>
    /// <returns>A task that completes when it is disposed.</returns>
    public ValueTask DisposeAsync() => proxyConnection.DisposeAsync();
}

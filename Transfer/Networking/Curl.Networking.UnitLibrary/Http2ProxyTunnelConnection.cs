using System.Globalization;
using System.Net;

using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A tunnel through an HTTPS proxy that agreed on <c>h2</c> by ALPN: one HTTP/2 <c>CONNECT</c>
/// stream (RFC 9113 section 8.5) on the proxy's connection, whose DATA frames carry the
/// target's bytes both ways (ADR-0408 decision 4). Presented as an <see cref="IConnection" />,
/// so the target's TLS and every protocol run over it as over the HTTP/1.1 tunnel.
/// </summary>
/// <remarks>
/// A read and a write may run at the same time, as over a socket (BL-7072, ADR-1710). The proxy's frames are taken in by one
/// receive at a time (<see cref="JoinReceive" />), which every read without data and every write without window waits for
/// together; it belongs to the tunnel, so a caller that is cancelled leaves it running and loses no part of a frame.
/// </remarks>
internal sealed class Http2ProxyTunnelConnection : IConnection
{
    /// <summary>curl's text for exit 56 when it has no message of its own for the failure.</summary>
    internal const string ReceiveFailed = "Failure when receiving data from the peer";

    // curl fails the header callback for a field that comes before :status, and prints nghttp2's return code and words.
    private const string HeaderBeforeStatus = "process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed";

    private readonly IConnection _proxyConnection;
    private readonly Http2TunnelFrameConnection _frames;
    private readonly Http2Connection _http2;
    private readonly int _streamId;

    // Taken for every use of _http2, of the queue in _frames and of the fields below; never held while waiting for the network.
    private readonly SemaphoreSlim _stateTurn = new(1, 1);
    private readonly CancellationTokenSource _disposing = new();
    private readonly Queue<ReadOnlyMemory<byte>> _received = new();
    private ReadOnlyMemory<byte> _partlyRead;
    private Task _receiving = Task.CompletedTask;
    private bool _ended;
    private IOException? _failure;

    private Http2ProxyTunnelConnection(IConnection proxyConnection, Http2TunnelFrameConnection frames, Http2Connection http2, int streamId)
    {
        _proxyConnection = proxyConnection;
        _frames = frames;
        _http2 = http2;
        _streamId = streamId;
    }

    /// <inheritdoc />
    public bool IsSecure => _proxyConnection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => _proxyConnection.RemoteEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => _proxyConnection.LocalEndPoint;

    /// <inheritdoc />
    /// <remarks>The socket to the proxy, as libcurl gives through a tunnel.</remarks>
    public nint? SocketHandle => _proxyConnection.SocketHandle;

    /// <summary>
    /// Gets the CONNECT request's header fields: <c>:method</c> and <c>:authority</c> only, no
    /// <c>:scheme</c> or <c>:path</c> (RFC 9113 section 8.5), then <c>proxy-authorization</c>
    /// when there is one and <c>user-agent</c> when there is one, as curl 8.18.0 sent them
    /// (measured, BL-1413 Notes).
    /// </summary>
    /// <param name="authority">The target as <c>host:port</c>.</param>
    /// <param name="proxyAuthorization">The <c>Proxy-Authorization</c> value, or <see langword="null" />.</param>
    /// <param name="userAgent">The <c>User-Agent</c> value, or <see langword="null" />.</param>
    /// <returns>The header fields in the order they are sent.</returns>
    internal static IReadOnlyList<HeaderField> ConnectHeaderFields(string authority, string? proxyAuthorization, string? userAgent)
    {
        List<HeaderField> fields = [new(":method", "CONNECT"), new(":authority", authority)];
        if (proxyAuthorization is not null)
        {
            fields.Add(new("proxy-authorization", proxyAuthorization));
        }

        if (userAgent is not null)
        {
            fields.Add(new("user-agent", userAgent));
        }

        return fields;
    }

    /// <summary>
    /// Sends the HTTP/2 preface and the CONNECT on stream 1 of <paramref name="proxyConnection" />,
    /// then reads the proxy's final status.
    /// </summary>
    /// <param name="proxyConnection">The proxy's TLS connection, which agreed on <c>h2</c>.</param>
    /// <param name="headerFields">The CONNECT's header fields (<see cref="ConnectHeaderFields" />).</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>
    /// The proxy's status code, <c>0</c> when it closed the connection before one, and the
    /// tunnel when the status is <c>2xx</c>, else <see langword="null" />.
    /// </returns>
    /// <exception cref="Http2ProxyConnectFailedException">
    /// The proxy reset or refused the stream, answered it with no usable status, broke HTTP/2, or its
    /// connection failed: exit 56, as curl 8.24.0 (measured, ADR-1686).
    /// </exception>
    internal static async ValueTask<(int StatusCode, Http2ProxyTunnelConnection? Tunnel)> OpenAsync(
        IConnection proxyConnection,
        IReadOnlyList<HeaderField> headerFields,
        CancellationToken cancellationToken)
    {
        var frames = new Http2TunnelFrameConnection(proxyConnection);
        var http2 = new Http2Connection(new ConnectionStream(frames));
        var streamId = await SendConnectAsync(proxyConnection, frames, http2, headerFields, cancellationToken).ConfigureAwait(false);
        var statusCode = await ReadConnectStatusAsync(frames, http2, cancellationToken).ConfigureAwait(false);
        return statusCode is >= 200 and < 300
            ? (statusCode, new Http2ProxyTunnelConnection(proxyConnection, frames, http2, streamId))
            : (statusCode, null);
    }

    // A failed send is exit 56 too, unlike the HTTP/1.1 CONNECT's 55: with the TLS alert still waiting on the
    // connection when there is one, else curl's "Send failure: ..." (measured with curl 8.24.0, BL-6979 Notes).
    private static async ValueTask<int> SendConnectAsync(IConnection proxyConnection, Http2TunnelFrameConnection frames, Http2Connection http2, IReadOnlyList<HeaderField> headerFields, CancellationToken cancellationToken)
    {
        try
        {
            await http2.SendPrefaceAsync(cancellationToken).ConfigureAwait(false);
            var streamId = http2.OpenStream();
            await http2.WriteHeadersAsync(streamId, new HpackEncoder().Encode(headerFields), isEndStream: false, cancellationToken).ConfigureAwait(false);
            await frames.FlushAsync(cancellationToken).ConfigureAwait(false);
            return streamId;
        }
        catch (IOException failure)
        {
            throw new Http2ProxyConnectFailedException(
                await HttpProxyTunnelRequestSender.PendingAlertTextAsync(proxyConnection, cancellationToken).ConfigureAwait(false)
                ?? CurlSocketErrorText.SendFailure(failure)
                ?? ReceiveFailed);
        }
    }

    /// <summary>Reads the CONNECT's final status, turning every way the proxy can end the exchange without one into curl's failure.</summary>
    private static async ValueTask<int> ReadConnectStatusAsync(Http2TunnelFrameConnection frames, Http2Connection http2, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadFinalStatusAsync(frames, http2, cancellationToken).ConfigureAwait(false);
        }
        catch (EndOfStreamException)
        {
            // The connection closed part way through a frame, which curl takes as closed.
            return 0;
        }
        catch (IOException failure)
        {
            throw new Http2ProxyConnectFailedException(HttpProxyTunnel.ReadFailureText(failure) ?? ReceiveFailed);
        }
        catch (Exception refusal) when (refusal is Http2StreamResetException or Http2GoAwayException or Http2ProtocolException or HpackDecodingException)
        {
            throw new Http2ProxyConnectFailedException(ReceiveFailed);
        }
    }

    /// <summary>
    /// Reads header blocks until one holds a final (non-<c>1xx</c>) <c>:status</c>, decoding every
    /// block so the HPACK table stays in step.
    /// </summary>
    /// <returns>The status, or <c>0</c> when the proxy closed the connection between frames.</returns>
    private static async ValueTask<int> ReadFinalStatusAsync(Http2TunnelFrameConnection frames, Http2Connection http2, CancellationToken cancellationToken)
    {
        var decoder = new HpackDecoder();
        var isFirstBlock = true;
        while (!http2.IsClosedByPeer)
        {
            await frames.BufferFrameAsync(cancellationToken).ConfigureAwait(false);
            var frame = await HandleFramePastCoveringGoAwayAsync(http2, cancellationToken).ConfigureAwait(false);

            // An acknowledgement still going out would be cancelled with the connect, and every send behind it.
            await frames.LastSend.ConfigureAwait(false);
            if (frame is { Type: Http2FrameType.Headers })
            {
                var statusCode = StatusOf(decoder.Decode(frame.Content.Span), isFirstBlock);
                if (statusCode >= 200)
                {
                    return statusCode;
                }

                isFirstBlock = false;
            }
        }

        return 0;
    }

    /// <summary>
    /// Handles the buffered frame. A GOAWAY that covers the CONNECT stream changes nothing for it, whatever error it carries: curl
    /// goes on waiting for the proxy (measured, ADR-1686), so only one that refused the stream is thrown on.
    /// </summary>
    private static async ValueTask<Http2StreamFrame?> HandleFramePastCoveringGoAwayAsync(Http2Connection http2, CancellationToken cancellationToken)
    {
        try
        {
            return await http2.ReadFrameAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Http2GoAwayException) when (IsStreamOpen(http2))
        {
            return null;
        }
    }

    // The CONNECT is the connection's only stream.
    private static bool IsStreamOpen(Http2Connection http2) => http2.OpenStreamCount > 0;

    /// <summary>
    /// Gives a header block's status. curl fails on a first block whose first field is not <c>:status</c> as it reads the
    /// field; nghttp2 resets the stream for any other block that starts without one, or with one that is no number.
    /// </summary>
    private static int StatusOf(IReadOnlyList<HeaderField> fields, bool isFirstBlock)
    {
        if (fields.Count == 0)
        {
            throw new Http2ProxyConnectFailedException(ReceiveFailed);
        }

        if (fields[0].Name != ":status")
        {
            throw new Http2ProxyConnectFailedException(isFirstBlock ? HeaderBeforeStatus : ReceiveFailed);
        }

        return int.TryParse(fields[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            ? code
            : throw new Http2ProxyConnectFailedException(ReceiveFailed);
    }

    /// <inheritdoc />
    /// <exception cref="HttpProxyTunnelEndedException">
    /// The proxy reset the stream with an error, refused it with GOAWAY, broke HTTP/2 or closed its connection
    /// without ending the stream. A reset with NO_ERROR is the end of the data instead, as in curl.
    /// </exception>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task receiving;
            await _stateTurn.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_ended || HasReceivedData)
                {
                    return TakeReceived(buffer.Span);
                }

                receiving = _failure is null ? JoinReceive() : throw _failure;
            }
            finally
            {
                _ = _stateTurn.Release();
            }

            await receiving.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private bool HasReceivedData => !_partlyRead.IsEmpty || _received.Count > 0;

    private int TakeReceived(Span<byte> buffer)
    {
        var taken = 0;
        while (taken < buffer.Length && (!_partlyRead.IsEmpty || _received.TryDequeue(out _partlyRead)))
        {
            var count = Math.Min(buffer.Length - taken, _partlyRead.Length);
            _partlyRead.Span[..count].CopyTo(buffer[taken..]);
            _partlyRead = _partlyRead[count..];
            taken += count;
        }

        return taken;
    }

    /// <summary>
    /// Sends <paramref name="buffer" /> in DATA frames, as much as the flow-control windows let
    /// through at a time, waiting for the proxy's WINDOW_UPDATE when they are spent; DATA that
    /// arrives meanwhile is kept for <see cref="ReadAsync" />. Bytes for a stream the
    /// proxy closed without an error are dropped: the next read reports the end.
    /// </summary>
    /// <exception cref="HttpProxyTunnelEndedException">
    /// The proxy ended the tunnel, or a read of its connection failed, while the windows were spent or before.
    /// </exception>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        while (!buffer.IsEmpty)
        {
            Task sentOrReceived;
            await _stateTurn.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfReceiveFailed();
                if (!IsStreamOpen(_http2))
                {
                    return;
                }

                var sent = await _http2.WriteDataAsync(_streamId, buffer, isEndStream: false, _disposing.Token).ConfigureAwait(false);
                buffer = buffer[sent..];

                // Joined before the turn is given up: a WINDOW_UPDATE handled after this look at the windows ends the
                // very receive that is waited for, so it cannot be missed.
                sentOrReceived = sent == 0 ? JoinReceive() : _frames.LastSend;
            }
            finally
            {
                _ = _stateTurn.Release();
            }

            await sentOrReceived.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // A receive that fails under a send is the receive's failure, exit 56, not the send's.
    private void ThrowIfReceiveFailed()
    {
        if (_failure is not null)
        {
            throw _failure as HttpProxyTunnelEndedException ?? new HttpProxyTunnelEndedException(HttpProxyTunnel.ReadFailureText(_failure));
        }
    }

    /// <summary>
    /// Gives the receive of the proxy's next frame, starting it when none is running; the caller holds the turn. Frames
    /// are read only while someone waits for one, so TCP holds back a proxy that sends to a tunnel nobody uses.
    /// </summary>
    private Task JoinReceive() => _receiving = _receiving.IsCompleted ? ReceiveAsync() : _receiving;

    private async Task ReceiveAsync()
    {
        await _frames.BufferFrameAsync(_disposing.Token).ConfigureAwait(false);
        await _stateTurn.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            await HandleFrameAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _stateTurn.Release();
        }
    }

    /// <summary>
    /// Handles the buffered frame and keeps what it brought: DATA, the stream's end, or how the proxy or its connection
    /// failed the tunnel, which is thrown only after the DATA before it was read.
    /// </summary>
    private async Task HandleFrameAsync()
    {
        try
        {
            Accept(await HandleFramePastCoveringGoAwayAsync(_http2, _disposing.Token).ConfigureAwait(false));
        }
        catch (Http2StreamResetException reset) when (reset.ErrorCode == Http2ErrorCode.NoError)
        {
            _ended = true;
        }
        catch (Http2StreamResetException reset)
        {
            _failure = StreamReset(reset.ErrorCode);
        }
        catch (Http2GoAwayException)
        {
            // nghttp2 closes a stream a GOAWAY leaves unprocessed with REFUSED_STREAM.
            _failure = StreamReset(Http2ErrorCode.RefusedStream);
        }
        catch (Http2ProtocolException)
        {
            _failure = new HttpProxyTunnelEndedException(null);
        }
        catch (IOException failure)
        {
            _failure = failure;
        }
    }

    private HttpProxyTunnelEndedException StreamReset(Http2ErrorCode errorCode) =>
        new($"HTTP/2 stream {_streamId} reset by server (error 0x{(uint)errorCode:x} {Http2ErrorCodeName.Of(errorCode)})");

    private void Accept(Http2StreamFrame? frame)
    {
        if (frame is { Type: Http2FrameType.Data, Content.IsEmpty: false })
        {
            _received.Enqueue(frame.Content);
        }

        _ended |= frame is { IsEndStream: true };
        if (_http2.IsClosedByPeer)
        {
            _failure = new HttpProxyTunnelEndedException(null);
        }
    }

    /// <inheritdoc />
    public async ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        Task flushing;
        await _stateTurn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            flushing = _frames.FlushAsync(_disposing.Token).AsTask();
        }
        finally
        {
            _ = _stateTurn.Release();
        }

        await flushing.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cancels the receive and the sends still running, waits until they have let go of the proxy's connection, and
    /// disposes it.
    /// </summary>
    /// <returns>A task that completes when the connection is disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        await _disposing.CancelAsync().ConfigureAwait(false);
        await _receiving.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _frames.LastSend.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _frames.DisposeAsync().ConfigureAwait(false);
    }
}

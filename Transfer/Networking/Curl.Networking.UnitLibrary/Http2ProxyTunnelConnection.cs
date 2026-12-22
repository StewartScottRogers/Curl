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
internal sealed class Http2ProxyTunnelConnection : IConnection
{
    /// <summary>curl's text for exit 56 when it has no message of its own for the failure.</summary>
    internal const string ReceiveFailed = "Failure when receiving data from the peer";

    // curl fails the header callback for a field that comes before :status, and prints nghttp2's return code and words.
    private const string HeaderBeforeStatus = "process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed";

    private readonly IConnection _proxyConnection;
    private readonly Http2Connection _http2;
    private readonly int _streamId;
    private ReadOnlyMemory<byte> _received;
    private bool _ended;
    private HttpProxyTunnelEndedException? _failure;

    private Http2ProxyTunnelConnection(IConnection proxyConnection, Http2Connection http2, int streamId)
    {
        _proxyConnection = proxyConnection;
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
        var http2 = new Http2Connection(new ConnectionStream(proxyConnection));
        var streamId = await SendConnectAsync(proxyConnection, http2, headerFields, cancellationToken).ConfigureAwait(false);
        var statusCode = await ReadConnectStatusAsync(http2, cancellationToken).ConfigureAwait(false);
        return statusCode is >= 200 and < 300
            ? (statusCode, new Http2ProxyTunnelConnection(proxyConnection, http2, streamId))
            : (statusCode, null);
    }

    // A failed send is exit 56 too, unlike the HTTP/1.1 CONNECT's 55: with the TLS alert still waiting on the
    // connection when there is one, else curl's "Send failure: ..." (measured with curl 8.24.0, BL-6979 Notes).
    private static async ValueTask<int> SendConnectAsync(IConnection proxyConnection, Http2Connection http2, IReadOnlyList<HeaderField> headerFields, CancellationToken cancellationToken)
    {
        try
        {
            await http2.SendPrefaceAsync(cancellationToken).ConfigureAwait(false);
            var streamId = http2.OpenStream();
            await http2.WriteHeadersAsync(streamId, new HpackEncoder().Encode(headerFields), isEndStream: false, cancellationToken).ConfigureAwait(false);
            await proxyConnection.FlushAsync(cancellationToken).ConfigureAwait(false);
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
    private static async ValueTask<int> ReadConnectStatusAsync(Http2Connection http2, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadFinalStatusAsync(http2, cancellationToken).ConfigureAwait(false);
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
    private static async ValueTask<int> ReadFinalStatusAsync(Http2Connection http2, CancellationToken cancellationToken)
    {
        var decoder = new HpackDecoder();
        var isFirstBlock = true;
        while (!http2.IsClosedByPeer)
        {
            var frame = await ReadFramePastCoveringGoAwayAsync(http2, cancellationToken).ConfigureAwait(false);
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
    /// Reads one frame. A GOAWAY that covers the CONNECT stream changes nothing for it, whatever error it carries: curl
    /// goes on waiting for the proxy (measured, ADR-1686), so only one that refused the stream is thrown on.
    /// </summary>
    private static async ValueTask<Http2StreamFrame?> ReadFramePastCoveringGoAwayAsync(Http2Connection http2, CancellationToken cancellationToken)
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
        while (_received.IsEmpty && !_ended)
        {
            ThrowIfFailed();
            await ReceiveAsync(cancellationToken).ConfigureAwait(false);
        }

        var count = Math.Min(buffer.Length, _received.Length);
        _received[..count].CopyTo(buffer);
        _received = _received[count..];
        return count;
    }

    /// <summary>
    /// Sends <paramref name="buffer" /> in DATA frames, as much as the flow-control windows let
    /// through at a time, reading the proxy's frames for its WINDOW_UPDATE when they are spent
    /// and keeping any DATA that arrives meanwhile for <see cref="ReadAsync" />. Bytes for a stream the
    /// proxy closed without an error are dropped: the next read reports the end.
    /// </summary>
    /// <exception cref="HttpProxyTunnelEndedException">
    /// The proxy ended the tunnel, or its connection failed, while the windows were spent or before.
    /// </exception>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        ThrowIfFailed();
        while (!buffer.IsEmpty && IsStreamOpen(_http2))
        {
            var sent = await _http2.WriteDataAsync(_streamId, buffer, isEndStream: false, cancellationToken).ConfigureAwait(false);
            buffer = buffer[sent..];
            if (sent == 0)
            {
                await ReceiveWhileSendingAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    // A receive that fails under a send is the receive's failure, exit 56, not the send's.
    private async ValueTask ReceiveWhileSendingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            throw new HttpProxyTunnelEndedException(HttpProxyTunnel.ReadFailureText(failure));
        }

        ThrowIfFailed();
    }

    private void ThrowIfFailed()
    {
        if (_failure is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>
    /// Reads one frame and keeps what it brought: DATA, the stream's end, or how the proxy failed the tunnel, which
    /// is thrown only after the DATA before it was read.
    /// </summary>
    private async ValueTask ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            Accept(await ReadFramePastCoveringGoAwayAsync(_http2, cancellationToken).ConfigureAwait(false));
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
    }

    private HttpProxyTunnelEndedException StreamReset(Http2ErrorCode errorCode) =>
        new($"HTTP/2 stream {_streamId} reset by server (error 0x{(uint)errorCode:x} {Http2ErrorCodeName.Of(errorCode)})");

    private void Accept(Http2StreamFrame? frame)
    {
        if (frame is { Type: Http2FrameType.Data })
        {
            _received = _received.IsEmpty ? frame.Content : (byte[])[.. _received.Span, .. frame.Content.Span];
        }

        _ended |= frame is { IsEndStream: true };
        if (_http2.IsClosedByPeer)
        {
            _failure = new HttpProxyTunnelEndedException(null);
        }
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => _proxyConnection.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _proxyConnection.DisposeAsync();
}

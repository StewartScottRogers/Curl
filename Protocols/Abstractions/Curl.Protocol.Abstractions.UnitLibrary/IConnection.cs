using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// A bidirectional byte stream to a remote peer: the seam that keeps protocol
/// implementations off the network during tests.
/// </summary>
/// <remarks>
/// Protocol handlers accept this interface and never construct a
/// <see cref="System.Net.Sockets.Socket" />, <c>SslStream</c> or <c>HttpClient</c>
/// themselves. A unit test supplies an implementation that replays recorded bytes,
/// so wire-level behaviour is asserted without a server; production supplies one
/// backed by a real socket, wrapped in TLS when the scheme is secure.
/// </remarks>
public interface IConnection : IAsyncDisposable
{
    /// <summary>
    /// Gets a value indicating whether traffic on this connection is encrypted.
    /// </summary>
    bool IsSecure { get; }

    /// <summary>
    /// Gets the remote endpoint, or <see langword="null" /> when the implementation
    /// has no meaningful address, as is the case for a fake used in a test.
    /// </summary>
    EndPoint? RemoteEndPoint { get; }

    /// <summary>
    /// Gets the local endpoint of the connection, or <see langword="null" />, the default,
    /// when the implementation has no meaningful address.
    /// </summary>
    /// <remarks>
    /// FTP's <c>-P -</c> announces this address for its active-mode data connection. Only
    /// the TCP connection overrides it, so no other implementation or test fake has to
    /// (ADR-0102).
    /// </remarks>
    EndPoint? LocalEndPoint => null;

    /// <summary>
    /// Gets the operating system handle of the socket the connection runs on (a file
    /// descriptor on Linux and macOS, a <c>SOCKET</c> on Windows), or <see langword="null" />,
    /// the default, when it runs on none, as an in-memory connection or a test fake does.
    /// </summary>
    /// <remarks>
    /// The TCP connection gives its socket's handle; every connection that wraps another (TLS,
    /// the pool, a trace, a tunnel through an HTTP/2 proxy) gives its inner connection's, so
    /// through a proxy it is the socket to the proxy, as in libcurl. The multi handle hands it to
    /// a libcurl application's socket callback to poll (ADR-0820, BL-3846).
    /// </remarks>
    nint? SocketHandle => null;

    /// <summary>
    /// Gets the server the connection was opened for and its route there, which decides what TLS session a later
    /// handshake over it may offer; or <see langword="null" />, the default, when that is not known, and a handshake over
    /// it then offers and keeps no session (ADR-1877).
    /// </summary>
    /// <remarks>
    /// The connector knows it, so a pooled connection gives it, as does a TLS connection for the plaintext one under it:
    /// that is what a STARTTLS upgrade and an FTP data connection see.
    /// </remarks>
    TlsSessionPeer? TlsSessionPeer => null;

    /// <summary>
    /// Reads up to <paramref name="buffer" /> bytes from the peer.
    /// </summary>
    /// <param name="buffer">The destination for the bytes read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The number of bytes read, or zero once the peer has closed its side.
    /// </returns>
    ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="buffer" /> to the peer.
    /// </summary>
    /// <param name="buffer">The bytes to send.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the bytes have been handed to the transport.</returns>
    ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken);

    /// <summary>
    /// Flushes any buffered outbound bytes.
    /// </summary>
    /// <param name="cancellationToken">Cancels the flush.</param>
    /// <returns>A task that completes when the buffer has drained.</returns>
    ValueTask FlushAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes as many bytes of <paramref name="buffer" /> as the transport takes now, without waiting for the
    /// peer to read, as libcurl's <c>Curl_senddata</c> does for a connect-only WebSocket's <c>curl_ws_send</c>
    /// (BL-6867, ADR-1653).
    /// </summary>
    /// <param name="buffer">The bytes to send.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>
    /// How many bytes, from the front of <paramref name="buffer" />, the transport took: 0 when it can take none
    /// now. The default writes and flushes the whole buffer, waiting as <see cref="WriteAsync" /> does, and answers
    /// its length; only a connection that knows how much fits without waiting overrides it.
    /// </returns>
    async ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        await WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        await FlushAsync(cancellationToken).ConfigureAwait(false);
        return buffer.Length;
    }

    /// <summary>
    /// Marks the connection as able to carry another request once this one is disposed:
    /// the response has been read to its end and the protocol says the connection persists
    /// (ADR-0050).
    /// </summary>
    /// <remarks>
    /// The caller still disposes the connection. A pooled connection returns to its pool on
    /// dispose when it was marked, and closes otherwise; every other implementation ignores
    /// the mark, which is what the default does, so forgetting to call this closes the
    /// connection rather than wrongly reusing it.
    /// </remarks>
    void MarkReusable()
    {
    }

    /// <summary>
    /// Gets the protocol session a transfer that earlier had this connection left with it
    /// (<see cref="TryHoldSession" />), or <see langword="null" />, the default, when there is
    /// none.
    /// </summary>
    IConnectionSession? Session => null;

    /// <summary>
    /// Asks the connection to hold <paramref name="session" />: to keep it for the next transfer
    /// that has the connection, and to call its <see cref="IConnectionSession.ShutDownAsync" />
    /// before the connection closes (BL-817).
    /// </summary>
    /// <param name="session">The protocol's session on this connection.</param>
    /// <returns>
    /// <see langword="true" /> when the connection holds it; <see langword="false" />, the
    /// default, when it holds none, and the caller shuts the session down itself before
    /// disposing the connection. Only a pooled connection, which outlives a transfer, holds one.
    /// </returns>
    bool TryHoldSession(IConnectionSession session) => false;

    /// <summary>
    /// Gets where HTTP Negotiate authentication to the origin stands on this connection, kept
    /// for every request and transfer the connection carries, as curl keeps it on the
    /// connection (BL-6730, ADR-1628); or <see langword="null" />, the default, for a connection
    /// that keeps none, whose requests then start Negotiate afresh each time.
    /// </summary>
    /// <remarks>
    /// Only a pooled connection, which outlives a transfer, keeps one: a later lease of it
    /// gives the same instance.
    /// </remarks>
    HttpNegotiateConnectionState? NegotiateState => null;

    /// <summary>
    /// Gets where HTTP Negotiate authentication to the forward proxy stands on this connection, kept
    /// as <see cref="NegotiateState" /> is for the origin, curl's <c>conn-&gt;proxy_negotiate_state</c>
    /// (BL-7104); <see langword="null" />, the default, for a connection that keeps none.
    /// </summary>
    HttpNegotiateConnectionState? ProxyNegotiateState => null;

    /// <summary>
    /// Notes that a request about to go out carries an NTLM or Negotiate value for the origin, which
    /// authenticates the connection rather than the request: from now on it carries only requests of
    /// <paramref name="identity" /> (STD-520, ADR-1677).
    /// </summary>
    /// <remarks>
    /// Only a pooled connection, which outlives a transfer, keeps it; every other implementation ignores
    /// it, which is what the default does.
    /// </remarks>
    /// <param name="identity">Who the request acts as.</param>
    /// <param name="scheme"><see cref="HttpAuthSchemes.Negotiate" /> or <see cref="HttpAuthSchemes.Ntlm" />.</param>
    void MarkAuthenticatedAs(HttpRequestIdentity identity, HttpAuthSchemes scheme)
    {
    }

    /// <summary>
    /// Notes that a request about to go out carries a Negotiate value for the forward proxy the connection
    /// goes to: from now on it carries only requests that may answer the proxy with Negotiate (ADR-1677).
    /// The default ignores it, as <see cref="MarkAuthenticatedAs" />'s does.
    /// </summary>
    void MarkProxyAuthenticatedWithNegotiate()
    {
    }

    /// <summary>
    /// Shuts TLS down on this connection and hands back the plaintext connection it ran over,
    /// as FTP's <c>CCC</c> clears the control connection (BL-636, ADR-0280).
    /// </summary>
    /// <param name="sendCloseNotifyFirst">
    /// <see langword="true" /> to send <c>close_notify</c> and then read the server's, as
    /// <c>--ftp-ssl-ccc-mode active</c> does; <see langword="false" /> to read the server's
    /// <c>close_notify</c> and send none, as <c>passive</c> does.
    /// </param>
    /// <param name="cancellationToken">Cancels the shutdown.</param>
    /// <returns>
    /// The plaintext connection to carry on over, which is still disposed with this one; or
    /// <see langword="null" />, the default, when TLS could not be cleared: the connection is
    /// not TLS, the TLS build this one matches fails the shutdown as curl's Schannel build
    /// does, or the server ended the connection or sent data instead of <c>close_notify</c>.
    /// </returns>
    ValueTask<IConnection?> ClearTlsAsync(bool sendCloseNotifyFirst, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IConnection?>(null);

    /// <summary>
    /// Ends the sending side of the connection gracefully before it is disposed: a TLS
    /// connection sends <c>close_notify</c>, then the TCP connection under it shuts its send
    /// side down (FIN) and discards bytes already received but unread, so closing the socket
    /// does not reset the connection. FTP calls it on a data connection before the
    /// end-of-transfer reply, as curl 8.22.0 does, since servers such as Rebex answer
    /// <c>426</c> to a data connection that ends with a reset (BL-3179, ADR-0770).
    /// </summary>
    /// <param name="cancellationToken">Cancels the shutdown.</param>
    /// <returns>
    /// A task that completes when the send side has ended. The default does nothing: an
    /// implementation with no transport of its own, such as a test fake, has nothing to end.
    /// </returns>
    ValueTask ShutDownSendingAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <summary>
    /// Gets a value indicating whether another transfer is carried on the connection beside
    /// this one, on a stream of its own (<see cref="IConnectionSession.ConcurrentTransferLimit" />):
    /// curl 8.21.0 reports a connection left intact only when the last transfer on it ends
    /// (measured, BL-717). The default is <see langword="false" />: only a pooled connection
    /// is shared.
    /// </summary>
    bool IsSharedWithAnotherTransfer => false;

    /// <summary>
    /// Gets a value indicating whether the peer has already closed the connection, found
    /// without blocking and without taking a byte: the socket under it is readable and has
    /// nothing to read, as curl 8.21.0's <c>Curl_conn_is_alive</c> asks before it sends on a
    /// kept connection (BL-2018, ADR-0467). The default is <see langword="false" />: an
    /// implementation with no socket to ask is taken to be open.
    /// </summary>
    bool HasPeerClosed => false;

    /// <summary>
    /// Gets a value indicating whether the peer has sent bytes that nobody has read yet, found
    /// without blocking and without taking a byte: the socket under it has input waiting. An idle
    /// HTTP/1.1 connection with input waiting is not reused, as curl 8.24.0's
    /// <c>Curl_cpool_conn_seems_healthy</c> refuses it (RFC 9112 section 9.2; GF-0141, BL-6840): the
    /// bytes are a stray response, or a TLS close notification. The default is
    /// <see langword="false" />: an implementation with no socket to ask has nothing waiting.
    /// </summary>
    bool HasInputPending => false;
}

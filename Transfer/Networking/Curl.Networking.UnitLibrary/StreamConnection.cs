using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A plaintext <see cref="IConnection" /> over a <see cref="Stream" />. In production the
/// stream is the <see cref="System.Net.Sockets.NetworkStream" /> <see cref="TcpDialer" />
/// opens or <see cref="TcpPendingConnection" /> accepts; the connection owns the stream and
/// disposes it.
/// </summary>
/// <param name="stream">The stream to read from and write to.</param>
/// <param name="remoteEndPoint">The peer's address, or <see langword="null" /> when there is none.</param>
/// <param name="localEndPoint">
/// The local address of the socket under the stream, or <see langword="null" /> when there is none.
/// </param>
public sealed class StreamConnection(Stream stream, EndPoint? remoteEndPoint, EndPoint? localEndPoint = null) : IConnection
{
    private readonly Stream _stream = stream ?? throw new ArgumentNullException(nameof(stream));

    /// <summary>
    /// Gets <see langword="false" />: this connection is never encrypted. A secure
    /// connection comes from <see cref="ITlsProvider" />.
    /// </summary>
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint { get; } = remoteEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint { get; } = localEndPoint;

    /// <inheritdoc />
    /// <remarks>
    /// The handle of the socket under a <see cref="NetworkStream" />; any other stream has none.
    /// </remarks>
    public nint? SocketHandle => _stream is NetworkStream network ? network.Socket.Handle : null;

    /// <summary>
    /// Gets the server the connection was opened for: <see langword="null" /> from a dialer, which knows only the address,
    /// and set by a test that hands the connection to a TLS provider without a connector.
    /// </summary>
    public TlsSessionPeer? TlsSessionPeer { get; init; }

    /// <summary>
    /// Gets whether a read failing with <see cref="SocketError.ConnectionAborted" /> is reported as
    /// <see cref="SocketError.ConnectionReset" />: <see langword="true" /> on Windows, set by tests on any
    /// platform (ADR-0419, BL-1450).
    /// </summary>
    /// <remarks>
    /// Windows answers a receive issued more than a few milliseconds after a peer's RST with
    /// WSAECONNABORTED, and one issued sooner, or already waiting, with WSAECONNRESET (measured,
    /// BL-1450). curl's <c>recv</c> runs inside that window and reports the reset; Curl's first read
    /// after a request comes later, so it reports the RST as the reset it was.
    /// </remarks>
    internal bool ReportsAbortedReadAsReset { get; init; } = OperatingSystem.IsWindows();

    /// <summary>
    /// Gets the check run before a write once the connection has read a byte, under
    /// <see cref="ReportsAbortedReadAsReset" />: whether the peer had
    /// already sent bytes, or its FIN, that the stream has not read yet. Before the first byte is read
    /// <see cref="HasUnreadBytesBeforeFirstRead" /> runs instead. Production asks the socket under a
    /// <see cref="NetworkStream" />; tests set it (ADR-0708, BL-2821, BL-3304).
    /// </summary>
    internal Func<Stream, bool> HasUnreadBytesOrEndBeforeWrite { get; init; } = HasSocketUnderUnreadBytesOrEnd;

    /// <summary>
    /// Gets the check run before each write on a connection that has not yet read a byte, under
    /// <see cref="ReportsAbortedReadAsReset" />: whether the
    /// peer had already sent bytes the stream has not read. A FIN seen there is not counted: a peer
    /// that resets right after accepting looks like one until the request is written (BL-5259).
    /// </summary>
    internal Func<Stream, bool> HasUnreadBytesBeforeFirstRead { get; init; } = HasSocketUnderUnreadBytes;

    private bool _hadUnreadBytesOrEndAtLastWrite;

    private bool _hasReadBytes;

    /// <inheritdoc />
    /// <remarks>
    /// Asks the socket under a <see cref="NetworkStream" />: readable with nothing to read means
    /// the peer's FIN, or a reset, has arrived. Any other stream has no socket to ask.
    /// </remarks>
    public bool HasPeerClosed => HasPeerClosedSocketUnder(_stream);

    /// <inheritdoc />
    /// <remarks>Asks the socket under a <see cref="NetworkStream" /> whether it has bytes to read.</remarks>
    public bool HasInputPending => HasInputPendingSocketUnder(_stream);

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool HasInputPendingSocketUnder(Stream stream) =>
        stream is NetworkStream network && network.Socket.Available > 0;

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool HasPeerClosedSocketUnder(Stream stream) =>
        stream is NetworkStream network && network.Socket.Poll(0, SelectMode.SelectRead) && network.Socket.Available == 0;

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool HasSocketUnderUnreadBytes(Stream stream) =>
        stream is NetworkStream network && network.Socket.Available > 0;

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool HasSocketUnderUnreadBytesOrEnd(Stream stream) =>
        stream is NetworkStream network && (network.Socket.Available > 0 || HasUnreadEnd(network.Socket));

    /// <summary>
    /// Peeks one byte from a readable socket with nothing to read: zero means the peer's FIN; a
    /// reset fails the peek and is not an end (ADR-0419 keeps rewording it).
    /// </summary>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool HasUnreadEnd(Socket socket)
    {
        try
        {
            return socket.Poll(0, SelectMode.SelectRead) && PeeksEnd(socket);
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether a one-byte peek finds the peer's FIN next. It never waits: the read the connection keeps
    /// pending can take the bytes that made the socket readable before the peek runs, and a waiting peek then
    /// blocks the write, and the peer waiting for that write, for good (BL-7156, ADR-1807).
    /// </summary>
    /// <param name="socket">The connection's socket.</param>
    /// <returns><see langword="true" /> when the FIN is next, <see langword="false" /> when bytes, a reset or nothing is.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    internal static bool PeeksEnd(Socket socket) =>
        ReceiveWithoutWaiting(socket, new byte[1], SocketFlags.Peek, out SocketError error) == 0 && error is SocketError.Success;

    // Puts the socket in non-blocking mode for the one receive and back, as NonBlockingSocketSend does for a send.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static int ReceiveWithoutWaiting(Socket socket, byte[] buffer, SocketFlags flags, out SocketError error)
    {
        bool wasBlocking = socket.Blocking;
        socket.Blocking = false;
        try
        {
            return socket.Receive(buffer, 0, buffer.Length, flags, out error);
        }
        finally
        {
            socket.Blocking = wasBlocking;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The aborted-to-reset rewrite (<see cref="ReportsAbortedReadAsReset" />) applies only when the
    /// last write found no unread bytes and no unread FIN: a peer that resets in answer to the
    /// request, or right after accepting (ADR-0419). A peer whose bytes were still unread at the
    /// write, as a proxy leaving bytes after its CONNECT reply and closing the tunnel (upstream
    /// test1802), keeps the abort, as curl's Schannel build prints it (ADR-0708); so does a peer
    /// whose FIN was unread at the write on a connection that had already read a byte, as a server
    /// that closed a kept connection curl then reuses (BL-3304, ADR-0878): Windows answers the reset
    /// of a connection it had a FIN on with WSAECONNABORTED however soon the receive runs.
    /// An unread FIN is not counted until the connection has read a byte, as Windows shows a peer's
    /// RST on a fresh connection that way (BL-5259).
    /// A read its own token cancelled ends with <see cref="OperationCanceledException" /> even when Windows
    /// reports it as <see cref="SocketError.OperationAborted" />, as it does for a cancel that meets the read
    /// as it starts, so a time limit ends the transfer as that limit and not as a receive failure (BL-7690).
    /// </remarks>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            int read = await _stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            _hasReadBytes |= read > 0;
            ThrowWhenTheEndIsAResetAHeldUpWriteWasToldOf(read, buffer.Length);
            return read;
        }
        catch (IOException failure) when (ReportsAbortedReadAsReset && !_hadUnreadBytesOrEndAtLastWrite && IsConnectionAborted(failure))
        {
            throw new IOException(failure.Message, new SocketException((int)SocketError.ConnectionReset));
        }
        catch (IOException failure) when (cancellationToken.IsCancellationRequested && IsOperationAborted(failure))
        {
            throw new OperationCanceledException(failure.Message, failure, cancellationToken);
        }
    }

    // Linux tells one call only of a reset. When that is a send the socket was holding up, the read finds a bare end,
    // and curl's answer, Recv failure (exit 56), would be lost; the socket itself still says it was reset (BL-7381,
    // ADR-1995). A connection whose send side this end has shut down closes without any reset, so it is not asked.
    private void ThrowWhenTheEndIsAResetAHeldUpWriteWasToldOf(int read, int room)
    {
        if (read == 0 && room > 0 && _lastWriteWasHeldUp && !_hasShutDownSending && WasReset(_stream))
        {
            SocketException reset = new((int)SocketError.ConnectionReset);
            throw new IOException(reset.Message, reset);
        }
    }

    private bool _lastWriteWasHeldUp;

    private bool _hasShutDownSending;

    /// <summary>
    /// Gets the check run when a read finds the end after a write was held up: whether the connection was reset rather
    /// than closed. Production asks the TCP state of the socket under a <see cref="NetworkStream" /> on Linux, and
    /// answers no elsewhere; tests set it (BL-7381).
    /// </summary>
    internal Func<Stream, bool> WasReset { get; init; } = WasSocketUnderResetOnLinux;

    // TCP_INFO (11) of IPPROTO_TCP (6): its first byte is the state, TCP_CLOSE (7) after a reset and CLOSE_WAIT (8) after
    // the peer's FIN.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static bool WasSocketUnderResetOnLinux(Stream stream)
    {
        if (!OperatingSystem.IsLinux() || stream is not NetworkStream network)
        {
            return false;
        }

        Span<byte> state = stackalloc byte[1];
        return network.Socket.GetRawSocketOption(6, 11, state) == 1 && state[0] == 7;
    }

    private static bool IsConnectionAborted(IOException failure) =>
        failure.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionAborted };

    private static bool IsOperationAborted(IOException failure) =>
        failure.InnerException is SocketException { SocketErrorCode: SocketError.OperationAborted };

    /// <inheritdoc />
    /// <remarks>
    /// The checks before the write run only under <see cref="ReportsAbortedReadAsReset" />, which
    /// alone uses their answer. On Linux a peek at a reset connection takes the socket's pending
    /// error, so the write would fail with EPIPE where curl's <c>send</c> fails with ECONNRESET
    /// (ADR-1386, BL-5939).
    /// A write its own token cancelled ends with <see cref="OperationCanceledException" /> even when Windows
    /// reports it as <see cref="SocketError.OperationAborted" />, as <see cref="ReadAsync" /> does (BL-7691).
    /// </remarks>
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (ReportsAbortedReadAsReset)
        {
            _hadUnreadBytesOrEndAtLastWrite = _hasReadBytes ? HasUnreadBytesOrEndBeforeWrite(_stream) : HasUnreadBytesBeforeFirstRead(_stream);
        }

        ValueTask write = SendsAsSpaceFrees ? WriteAsSpaceFreesAsync(buffer, cancellationToken) : _stream.WriteAsync(buffer, cancellationToken);
        _lastWriteWasHeldUp = !write.IsCompletedSuccessfully;
        return write.IsCompletedSuccessfully ? write : ReportAbortedWriteAsCancellationAsync(write, cancellationToken);
    }

    private static async ValueTask ReportAbortedWriteAsCancellationAsync(ValueTask write, CancellationToken cancellationToken)
    {
        try
        {
            await write.ConfigureAwait(false);
        }
        catch (IOException failure) when (cancellationToken.IsCancellationRequested && IsOperationAborted(failure))
        {
            throw new OperationCanceledException(failure.Message, failure, cancellationToken);
        }
    }

    /// <summary>
    /// Gets whether <see cref="WriteAsync" /> sends as libcurl does on Linux: at once while the socket is writable,
    /// and once a second while it is not, each time what the send buffer takes then: <see langword="true" /> on Linux, set by tests on any platform (ADR-1946).
    /// </summary>
    /// <remarks>
    /// Linux reports a socket writable only once a third of its send buffer is free, but a send takes any free
    /// room. libcurl's once-a-second speed check sends into that room, so an upload to a server that has stopped
    /// reading goes on moving for some seconds, and <c>--speed-time</c> starts counting only after it stops.
    /// </remarks>
    internal bool SendsAsSpaceFrees { get; init; } = OperatingSystem.IsLinux();

    /// <summary>
    /// Gets the wait before each send under <see cref="SendsAsSpaceFrees" />: none when the socket under a
    /// <see cref="NetworkStream" /> is writable, else until it is or one second has passed; tests set it.
    /// </summary>
    internal Func<Stream, CancellationToken, ValueTask> WaitForRoomToSend { get; init; } = WaitUntilSocketUnderIsWritableOrOneSecond;

    private async ValueTask WriteAsSpaceFreesAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        while (true)
        {
            await WaitForRoomToSend(_stream, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (SendWithoutBlocking(_stream, buffer) is not { } taken)
            {
                await _stream.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
                return;
            }

            buffer = buffer[taken..];
            if (buffer.IsEmpty)
            {
                return;
            }
        }
    }

    // A socket in error counts as writable, and the send that follows reports the error.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static ValueTask WaitUntilSocketUnderIsWritableOrOneSecond(Stream stream, CancellationToken cancellationToken) =>
        stream is not NetworkStream network || network.Socket.Poll(0, SelectMode.SelectWrite)
            ? ValueTask.CompletedTask
            : new(Task.Run(() => WaitUpToOneSecondForWritable(network.Socket, cancellationToken), cancellationToken));

    // Waits in slices of 100 ms so that a cancelled write ends promptly.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static void WaitUpToOneSecondForWritable(Socket socket, CancellationToken cancellationToken)
    {
        int slices = 0;
        while (slices < 10 && !cancellationToken.IsCancellationRequested && !socket.Poll(100_000, SelectMode.SelectWrite))
        {
            slices++;
        }
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) =>
        new(_stream.FlushAsync(cancellationToken));

    /// <summary>
    /// Gets what <see cref="WriteWithoutBlockingAsync" /> runs on the stream: how many bytes the socket under a
    /// <see cref="NetworkStream" /> took without waiting, or <see langword="null" /> for a stream with no socket;
    /// tests set it (BL-6872).
    /// </summary>
    internal Func<Stream, ReadOnlyMemory<byte>, int?> SendWithoutBlocking { get; init; } = NonBlockingSocketSend.SendWhatTheSocketTakes;

    /// <inheritdoc />
    /// <remarks>
    /// Sends what the socket's send buffer takes now, 0 when it is full (ADR-1656). A stream with no socket under it
    /// takes the whole buffer, waiting, as the interface's default does.
    /// </remarks>
    public async ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (SendWithoutBlocking(_stream, buffer) is { } taken)
        {
            _lastWriteWasHeldUp = taken < buffer.Length;
            return taken;
        }

        await WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        await FlushAsync(cancellationToken).ConfigureAwait(false);
        return buffer.Length;
    }

    /// <summary>
    /// Gets the send-side shutdown <see cref="ShutDownSendingAsync" /> runs on the stream.
    /// Production shuts down the send side of the socket under a <see cref="NetworkStream" />; tests set it (BL-3179).
    /// </summary>
    internal Action<Stream> ShutDownSendSide { get; init; } = ShutDownSendSideOfSocketUnder;

    /// <summary>
    /// Gets what disposing runs first, once the send side has been shut down. Production discards the bytes the socket
    /// under a <see cref="NetworkStream" /> has received but not read; tests set it.
    /// </summary>
    internal Action<Stream> DiscardUnreadInput { get; init; } = DiscardUnreadOfSocketUnder;

    /// <inheritdoc />
    /// <remarks>
    /// What the peer has sent stays readable: a TLS connection over this one reads its peer's answer after the FIN,
    /// and bytes dropped from under it break its records (ADR-2006). <see cref="DisposeAsync" /> discards what is
    /// still unread, so that the close that follows sends no reset (ADR-0770).
    /// </remarks>
    public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
    {
        _hasShutDownSending = true;
        ShutDownSendSide(_stream);
        return ValueTask.CompletedTask;
    }

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static void ShutDownSendSideOfSocketUnder(Stream stream)
    {
        if (stream is not NetworkStream network)
        {
            return;
        }

        try
        {
            network.Socket.Shutdown(SocketShutdown.Send);
        }
        catch (SocketException)
        {
            // The peer has already gone: there is no send side left to end.
        }
    }

    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    private static void DiscardUnreadOfSocketUnder(Stream stream)
    {
        if (stream is not NetworkStream network)
        {
            return;
        }

        try
        {
            byte[] discard = new byte[4096];
            // At most 64 KiB, so that a peer that keeps sending cannot hold the close; it gets a reset instead.
            for (int reads = 0; reads < 16 && network.Socket.Available > 0; reads++)
            {
                if (ReceiveWithoutWaiting(network.Socket, discard, SocketFlags.None, out _) == 0)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
            // The connection has already gone: there is nothing left to discard.
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (_hasShutDownSending)
        {
            DiscardUnreadInput(_stream);
        }

        return _stream.DisposeAsync();
    }
}

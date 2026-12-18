using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Sends what a socket's send buffer takes now and no more, as libcurl's <c>Curl_senddata</c> does on its
/// non-blocking sockets for a connect-only <c>curl_ws_send</c> (BL-6872, ADR-1656).
/// </summary>
internal static class NonBlockingSocketSend
{
    /// <summary>
    /// Sends the front of <paramref name="buffer" /> through the socket under <paramref name="stream" /> without waiting.
    /// </summary>
    /// <param name="stream">The connection's stream.</param>
    /// <param name="buffer">The bytes to send.</param>
    /// <returns>
    /// How many bytes the socket took, 0 when its send buffer is full, or <see langword="null" /> when
    /// <paramref name="stream" /> has no socket under it.
    /// </returns>
    /// <exception cref="IOException">The send failed for a reason other than a full send buffer.</exception>
    /// <remarks>
    /// The socket is put in non-blocking mode for the one send and put back: a blocking send of more than the buffer
    /// holds waits for the peer on Windows, and a send on a non-blocking socket reports <see cref="SocketError.WouldBlock" />
    /// on every platform instead. A read the WebSocket keeps pending is not disturbed, as a read waits on the
    /// socket's readiness whichever mode the socket is in.
    /// </remarks>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
    internal static int? SendWhatTheSocketTakes(Stream stream, ReadOnlyMemory<byte> buffer)
    {
        if (stream is not NetworkStream network)
        {
            return null;
        }

        if (buffer.IsEmpty)
        {
            return 0;
        }

        Socket socket = network.Socket;
        bool wasBlocking = socket.Blocking;
        socket.Blocking = false;
        try
        {
            int taken = socket.Send(buffer.Span, SocketFlags.None, out SocketError error);
            if (error is SocketError.Success)
            {
                return taken;
            }

            if (error is SocketError.WouldBlock or SocketError.NoBufferSpaceAvailable)
            {
                return 0;
            }

            throw new IOException($"Unable to write data to the transport connection: {new SocketException((int)error).Message}", new SocketException((int)error));
        }
        finally
        {
            socket.Blocking = wasBlocking;
        }
    }
}

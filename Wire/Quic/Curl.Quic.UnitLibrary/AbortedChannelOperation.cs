using System.Net.Sockets;

namespace Curl.Quic;

/// <summary>
/// Tells how a datagram channel's operation ends when its cancel is what ended it. On Windows a cancel that meets a
/// socket's read as it starts ends it with <see cref="SocketError.OperationAborted" /> and no
/// <see cref="OperationCanceledException" />: a <see cref="SocketException" /> from a UDP socket (BL-5565), an
/// <see cref="IOException" /> over one from the stream of a proxy's tunnel, as MASQUE's (BL-7689).
/// </summary>
internal static class AbortedChannelOperation
{
    /// <summary>
    /// Says whether <paramref name="error" /> is one a cancelled operation ends with. A socket closed under the operation
    /// gives the same error, so the caller also asks whether it cancelled the operation.
    /// </summary>
    /// <param name="error">What a send or receive threw.</param>
    /// <returns><see langword="true" /> for a cancellation or an aborted socket operation.</returns>
    public static bool Is(Exception error) =>
        error is OperationCanceledException || IsAbortedSocket(error) || (error is IOException && IsAbortedSocket(error.InnerException));

    private static bool IsAbortedSocket(Exception? error) => error is SocketException { SocketErrorCode: SocketError.OperationAborted };
}

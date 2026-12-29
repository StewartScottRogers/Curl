using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The <see cref="SocketError.ConnectionReset" /> a <see cref="CapsuleDatagramChannel" /> throws when a read of its tunnel
/// fails, or a write to a tunnel on an HTTP/2 proxy, which curl 8.24.0 ends with exit 56 too. It keeps what failed, so
/// the connect that breaks off is worded as curl words it (measured on Windows and Linux, BL-7598, ADR-2039).
/// </summary>
/// <param name="failure">The failed read or write of the connection to the proxy.</param>
/// <param name="isWrite">Whether <paramref name="failure" /> is a write's.</param>
internal sealed class UdpTunnelBrokenException(IOException failure, bool isWrite)
    : SocketException((int)SocketError.ConnectionReset, failure.Message)
{
    /// <summary>
    /// Gives curl's line for the failure: <c>Recv failure: ...</c> or <c>Send failure: ...</c> for a socket error, else the
    /// words of the HTTP/2 stream's end or of the TLS library, or <see langword="null" /> when curl has none of its own.
    /// </summary>
    /// <param name="isWindows">Whether the words are those of curl's build for Windows.</param>
    /// <returns>The line, or <see langword="null" />.</returns>
    internal string? CurlLine(bool isWindows) =>
        isWrite && failure is not HttpProxyTunnelEndedException
            ? CurlSocketErrorText.SendFailure(failure, isWindows)
            : CurlSocketErrorText.ReceiveFailure(failure, isWindows);
}

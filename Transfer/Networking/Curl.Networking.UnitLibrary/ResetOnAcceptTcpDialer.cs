using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Dials through <paramref name="inner" />, and counts a connect that ends with
/// <see cref="SocketError.ConnectionReset" /> as made: the server accepted the connection and reset it
/// before .NET read the connect's outcome, where curl 8.24.0 has already seen the connect succeed
/// (BL-7388, ADR-1978). A refused connect is <see cref="SocketError.ConnectionRefused" /> and is thrown on.
/// </summary>
/// <param name="inner">The dialer that opens the sockets.</param>
internal sealed class ResetOnAcceptTcpDialer(ITcpDialer inner) : ITcpDialer
{
    /// <inheritdoc />
    public async ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        try
        {
            return await inner.DialAsync(endPoint, cancellationToken).ConfigureAwait(false);
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionReset)
        {
            var localEndPoint = exception is BoundConnectFailedException bound
                ? bound.LocalEndPoint
                : new IPEndPoint(endPoint.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
            return new DialedTcpConnection(new ResetOnAcceptConnection(endPoint, localEndPoint), localEndPoint);
        }
    }

    /// <inheritdoc />
    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        inner.DialFromAsync(endPoint, localEndPoint, localPortCount, cancellationToken);

    /// <inheritdoc />
    public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
        inner.DialUnixSocketAsync(address, cancellationToken);

    /// <inheritdoc />
    public SocketException? FailureToOpenSocket(AddressFamily family) => inner.FailureToOpenSocket(family);
}

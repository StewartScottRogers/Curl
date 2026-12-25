using System.Net;
using System.Net.Sockets;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns;

/// <summary>A dialer that records each address dialled and refuses it.</summary>
internal sealed class DialedAddressRecorder : ITcpDialer
{
    /// <summary>Gets the addresses dialled, in order.</summary>
    public List<IPEndPoint> Dialled { get; } = [];

    public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        Dialled.Add(endPoint);
        throw new SocketException((int)SocketError.ConnectionRefused);
    }

    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        DialAsync(endPoint, cancellationToken);

    public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
        throw new AssertFailedException("No Unix socket is dialled.");
}

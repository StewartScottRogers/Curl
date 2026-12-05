using System.Net;
using System.Net.Sockets;

namespace Curl.Conformance.LibTest;

/// <summary>The loopback UDP socket <c>lib464.c</c> opens with <c>socket(AF_INET, SOCK_DGRAM, 0)</c>.</summary>
public sealed class Lib464DnsServerSocket : ILib464DnsServerSocket
{
    private readonly Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

    /// <inheritdoc/>
    public int LocalPort => ((IPEndPoint)socket.LocalEndPoint!).Port;

    /// <inheritdoc/>
    public void BindToLoopback() => socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));

    /// <inheritdoc/>
    public bool DatagramArrivesWithin(int microseconds) => socket.Poll(microseconds, SelectMode.SelectRead);

    /// <inheritdoc/>
    public void Dispose() => socket.Dispose();
}

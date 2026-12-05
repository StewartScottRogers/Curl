namespace Curl.Conformance.LibTest;

/// <summary>
/// The UDP socket <c>lib464.c</c> binds on the loopback address in the place of a DNS server, and later asks whether
/// any query reached. <see cref="Lib464"/> takes one so a test can make each step fail or a query arrive.
/// </summary>
public interface ILib464DnsServerSocket : IDisposable
{
    /// <summary>Gets the port the socket is bound to (<c>getsockname</c>).</summary>
    /// <exception cref="System.Net.Sockets.SocketException">The port cannot be read.</exception>
    int LocalPort { get; }

    /// <summary>Binds the socket to the loopback address on a port the system picks (<c>bind</c>).</summary>
    /// <exception cref="System.Net.Sockets.SocketException">The socket cannot be bound.</exception>
    void BindToLoopback();

    /// <summary>Waits up to <paramref name="microseconds"/> for a datagram to arrive (<c>select</c>).</summary>
    /// <param name="microseconds">How long to wait.</param>
    /// <returns>Whether a datagram arrived.</returns>
    bool DatagramArrivesWithin(int microseconds);
}

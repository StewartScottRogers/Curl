using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// A <see cref="NetworkStream" /> over a socket somebody else closes: disposing it ends its reads and writes and
/// leaves the socket open, neither shut down nor closed, for its owner's close-socket callback (ADR-1836).
/// </summary>
/// <param name="view">A view that does not own the socket (<see cref="SocketOwnership.ViewOf" />); the stream disposes it.</param>
internal sealed class UnownedSocketStream(Socket view) : NetworkStream(view, ownsSocket: false)
{
    /// <summary>Closes the stream, then disposes the view, so nothing touches the socket's number afterwards.</summary>
    public override void Close()
    {
        base.Close();
        Socket.Dispose();
    }
}

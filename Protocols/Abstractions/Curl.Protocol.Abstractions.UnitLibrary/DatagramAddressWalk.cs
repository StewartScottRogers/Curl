using System.Net;
using System.Net.Sockets;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Walks the addresses a datagram server's host name resolved to, so a request whose first address answers with an ICMP
/// port unreachable goes on to the next one, as the port's TCP extended protocols do (EXT-168): <c>localhost</c>
/// resolves to <c>::1</c> first, and a server that listens on IPv4 only is at <c>127.0.0.1</c>. Windows ends a UDP
/// transfer at the first refusal (curl's own behaviour, which an extension does not change for curl's protocols), so
/// the handler walks the addresses itself rather than rely on the connector's channel to do it.
/// CoAP, DNS and WebTransport share this walk (EXT-168, EXT-197).
/// </summary>
/// <param name="resolution">What the connector resolved the host to, or <see langword="null" /> when it did not say.</param>
public sealed class DatagramAddressWalk(DatagramResolution? resolution)
{
    private readonly List<IPAddress> untried = [.. resolution?.Addresses ?? []];

    /// <summary>
    /// Gives <see langword="true" /> when <paramref name="failure" /> is the refusal a connector's channel raises as its
    /// own exception type when the server's port is closed and no datagram has come back yet (a plain
    /// <see cref="SocketException" /> after a reply is not one).
    /// </summary>
    /// <param name="failure">The socket failure.</param>
    /// <returns>Whether another address is worth trying.</returns>
    public static bool IsPortUnreachable(SocketException failure) =>
        failure.GetType() != typeof(SocketException)
        && failure.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionRefused;

    /// <summary>Records that the channel to <paramref name="server" /> was refused, and with it every address resolved before that one.</summary>
    /// <param name="server">The endpoint the refused channel was last open to.</param>
    public void Refused(EndPoint server)
    {
        int index = server is IPEndPoint endPoint ? untried.IndexOf(endPoint.Address) : -1;
        untried.RemoveRange(0, index + 1);
    }

    /// <summary>Takes the next address that has not been refused.</summary>
    /// <returns>The address, or <see langword="null" /> when none is left.</returns>
    public IPAddress? Next()
    {
        if (untried.Count == 0)
        {
            return null;
        }

        IPAddress next = untried[0];
        untried.RemoveAt(0);
        return next;
    }
}

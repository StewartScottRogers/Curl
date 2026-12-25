using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Decides, before each TCP connect attempt of a connect, how its socket is opened: libcurl's
/// <c>CURLOPT_OPENSOCKETFUNCTION</c>, which curl 8.22.0's <c>cf_socket_open</c> calls before the
/// connect, and <c>CURLOPT_CLOSESOCKETFUNCTION</c> for an attempt whose connect fails (ADR-0903).
/// </summary>
/// <remarks>
/// Set on <see cref="ConnectTarget.SocketOpener" />; the connector asks it for every address its
/// address race dials, the proxy's included.
/// </remarks>
public interface ITcpSocketOpener
{
    /// <summary>
    /// Decides how the socket for the attempt to <paramref name="remoteEndPoint" /> is opened.
    /// </summary>
    /// <param name="remoteEndPoint">The address and port the attempt connects to.</param>
    /// <returns>
    /// <see cref="TcpSocketOpenDecision.Proceed" /> for the connector's own socket,
    /// <see cref="TcpSocketOpenDecision.Refuse" /> to fail the attempt as a socket that would not open,
    /// or <see cref="TcpSocketOpenDecision.Supplied" /> to use a socket the application made.
    /// </returns>
    TcpSocketOpenDecision Open(IPEndPoint remoteEndPoint);

    /// <summary>
    /// Tells the opener that the socket of the attempt to <paramref name="remoteEndPoint" /> closed
    /// because its connect failed or was abandoned; never called for a refused attempt, which opened none.
    /// </summary>
    /// <param name="remoteEndPoint">The address and port the attempt connected to.</param>
    void SocketClosed(IPEndPoint remoteEndPoint);

    /// <summary>
    /// Gets what takes each socket the connector creates itself, called with the address it connects to and the socket's
    /// number before the connect, or <see langword="null" /> when the connector keeps and closes its own. The taker then
    /// owns the socket: the connector reads and writes it by number and neither shuts it down nor closes it, as libcurl
    /// calls <c>CURLOPT_CLOSESOCKETFUNCTION</c> in place of <c>close()</c> (ADR-1836).
    /// </summary>
    Action<EndPoint, nint>? CreatedSocketTaker => null;
}

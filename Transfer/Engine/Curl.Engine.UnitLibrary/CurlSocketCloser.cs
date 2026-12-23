using Curl.Api.Callbacks;

namespace Curl.Engine;

/// <summary>
/// Calls <c>CURLOPT_CLOSESOCKETFUNCTION</c> for one socket at most once, however many times the connection over
/// it (or the plain connection ending TLS gave) is disposed; with no callback set, closing calls nothing (ADR-0610).
/// </summary>
/// <param name="socket">The socket the callbacks saw.</param>
/// <param name="close">The close-socket callback, or <see langword="null" /> when none is set.</param>
/// <param name="isTheConnectionsOwnSocket">
/// Whether <paramref name="socket" /> is the operating system socket the engine opened for the connection, which the
/// callback must see before the connection closes it (CGR-129, ADR-0842).
/// </param>
/// <param name="ownedSocket">
/// The operating system socket the engine opened for the socket-option callback and handed to the dialer (CGR-145),
/// closed after the callback; <see langword="null" /> when the engine owns none here.
/// </param>
internal sealed class CurlSocketCloser(CurlSocket socket, CloseSocketCallback? close, bool isTheConnectionsOwnSocket = false, IDisposable? ownedSocket = null)
{
    private int told;

    private int closed;

    /// <summary>Gets the socket the callbacks saw.</summary>
    internal CurlSocket Socket => socket;

    /// <summary>
    /// Gets a value indicating whether <see cref="Socket" /> is the engine's own operating system socket for the
    /// connection, so the close-socket callback runs before the connection is closed rather than after.
    /// </summary>
    internal bool IsTheConnectionsOwnSocket => isTheConnectionsOwnSocket;

    /// <summary>
    /// Calls the close-socket callback with <see cref="Socket" /> the first time, leaving the socket open for the
    /// connection over it to shut down; later calls do nothing.
    /// </summary>
    internal void TellCallback()
    {
        if (Interlocked.Exchange(ref told, 1) == 0)
        {
            close?.Invoke(socket);
        }
    }

    /// <summary>
    /// Calls the close-socket callback unless it has been called (<see cref="TellCallback" />), then closes the socket the
    /// engine owns, if any; later calls do nothing. A connection over that socket must be disposed first: it holds the
    /// socket's number, not the socket, and once this has freed the number another socket may be given it (BL-7216).
    /// </summary>
    internal void Close()
    {
        TellCallback();
        if (Interlocked.Exchange(ref closed, 1) == 0)
        {
            ownedSocket?.Dispose();
        }
    }
}

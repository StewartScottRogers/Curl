using Curl.Api.Callbacks;

namespace Curl.Engine;

/// <summary>
/// Closes one socket at most once, however many times the connection over it (or the plain connection ending TLS gave) is
/// disposed: through <c>CURLOPT_CLOSESOCKETFUNCTION</c> when it is set, which then alone closes the socket, as libcurl
/// calls it in place of <c>close()</c>, else by disposing the socket the engine opened, if any (ADR-0610, ADR-1836).
/// </summary>
/// <param name="socket">The socket the callbacks saw.</param>
/// <param name="close">The close-socket callback, or <see langword="null" /> when none is set.</param>
/// <param name="ownedSocket">
/// The operating system socket the engine opened for the socket-option callback and handed to the dialer (CGR-145), closed
/// here when no callback is set; <see langword="null" /> when the engine owns none here.
/// </param>
internal sealed class CurlSocketCloser(CurlSocket socket, CloseSocketCallback? close, IDisposable? ownedSocket = null)
{
    private int closed;

    /// <summary>Gets the socket the callbacks saw.</summary>
    internal CurlSocket Socket => socket;

    /// <summary>
    /// Calls the close-socket callback, or with none closes the socket the engine owns; later calls do nothing. A
    /// connection over that socket must be disposed first: it holds the socket's number, not the socket, and once the
    /// number is free another socket may be given it (BL-7216).
    /// </summary>
    internal void Close()
    {
        if (Interlocked.Exchange(ref closed, 1) != 0)
        {
            return;
        }

        if (close is not null)
        {
            close(socket);
        }
        else
        {
            ownedSocket?.Dispose();
        }
    }
}

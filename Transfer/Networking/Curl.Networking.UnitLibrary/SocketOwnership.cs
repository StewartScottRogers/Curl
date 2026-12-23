using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>Takes an operating system socket away from the <see cref="Socket" /> that owns it (ADR-1836).</summary>
public static class SocketOwnership
{
    /// <summary>
    /// Makes <paramref name="owner" /> let go of its socket, so that neither it nor its finalizer ever closes it, and
    /// gives the socket's number, which the caller then has to see closed.
    /// </summary>
    /// <remarks>
    /// <paramref name="owner" /> must not be used or disposed afterwards: disposing a <see cref="Socket" /> whose handle
    /// was let go of never returns (measured on .NET 10.0.16, BL-7243).
    /// </remarks>
    /// <param name="owner">The socket's owner, with no operation in progress.</param>
    /// <returns>The socket's number.</returns>
    public static nint LetGo(Socket owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        nint handle = owner.Handle;
        owner.SafeHandle.SetHandleAsInvalid();
        GC.SuppressFinalize(owner);
        return handle;
    }

    /// <summary>
    /// Gives a <see cref="Socket" /> that uses the socket numbered <paramref name="handle" /> without owning it: disposing
    /// it ends its reads and writes and neither shuts the socket down nor closes it.
    /// </summary>
    /// <param name="handle">The socket's number.</param>
    /// <returns>The view.</returns>
    /// <exception cref="SocketException">The number is no socket.</exception>
    public static Socket ViewOf(nint handle) => new(new SafeSocketHandle(handle, ownsHandle: false));
}

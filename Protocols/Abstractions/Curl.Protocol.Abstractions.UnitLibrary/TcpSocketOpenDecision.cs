namespace Curl.Protocol.Abstractions;

/// <summary>
/// What an <see cref="ITcpSocketOpener" /> decided for one TCP connect attempt: proceed with the
/// connector's own socket, refuse the attempt, use an operating system socket the application supplied, or use
/// the connection an application's socket number stands for where no operating system socket is behind it
/// (<see cref="ISuppliedSocketConnections" />, ADR-1652).
/// </summary>
public sealed class TcpSocketOpenDecision
{
    private TcpSocketOpenDecision(bool isRefused, nint? suppliedHandle, bool alreadyConnected, IConnection? suppliedConnection = null, bool openerClosesSocket = false)
    {
        IsRefused = isRefused;
        SuppliedHandle = suppliedHandle;
        AlreadyConnected = alreadyConnected;
        SuppliedConnection = suppliedConnection;
        OpenerClosesSocket = openerClosesSocket;
    }

    /// <summary>Gets the decision that the connector opens and connects its own socket.</summary>
    public static TcpSocketOpenDecision Proceed { get; } = new(isRefused: false, suppliedHandle: null, alreadyConnected: false);

    /// <summary>
    /// Gets the decision that no socket opens for the attempt (libcurl's <c>CURL_SOCKET_BAD</c>): it fails
    /// as a socket the operating system would not open does, with no TCP connection made, and the
    /// connect ends with exit 7 when every address is refused.
    /// </summary>
    public static TcpSocketOpenDecision Refuse { get; } = new(isRefused: true, suppliedHandle: null, alreadyConnected: false);

    /// <summary>Gets a value indicating whether the attempt is refused.</summary>
    public bool IsRefused { get; }

    /// <summary>
    /// Gets the operating system socket handle the application supplied, or <see langword="null" /> when
    /// the connector opens its own. The connector never closes it: the application owns it.
    /// </summary>
    public nint? SuppliedHandle { get; }

    /// <summary>
    /// Gets a value indicating whether <see cref="SuppliedHandle" /> is already connected, so the
    /// connector uses it as it is rather than connecting it.
    /// </summary>
    public bool AlreadyConnected { get; }

    /// <summary>
    /// Gets a value indicating whether the opener closes <see cref="SuppliedHandle" /> once the connection over it has
    /// ended, so the connector leaves it open and not shut down; otherwise the connector shuts it down (ADR-1836).
    /// </summary>
    public bool OpenerClosesSocket { get; }

    /// <summary>Creates the decision to use the socket the application made.</summary>
    /// <param name="handle">The operating system socket handle.</param>
    /// <param name="alreadyConnected">Whether the socket is already connected.</param>
    /// <param name="openerClosesSocket">Whether the opener closes the socket once the connection over it has ended.</param>
    /// <returns>The decision.</returns>
    public static TcpSocketOpenDecision Supplied(nint handle, bool alreadyConnected, bool openerClosesSocket = false) =>
        new(isRefused: false, handle, alreadyConnected, openerClosesSocket: openerClosesSocket);

    /// <summary>
    /// Gets the connection the application's socket stands for, already connected, which the connector uses as the
    /// attempt's connection without dialing; <see langword="null" /> for every other decision.
    /// </summary>
    public IConnection? SuppliedConnection { get; }

    /// <summary>
    /// Creates the decision to use <paramref name="connection" />, the connection the application's socket number
    /// stands for (<see cref="ISuppliedSocketConnections" />), as the attempt's connected socket.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <returns>The decision.</returns>
    public static TcpSocketOpenDecision SuppliedAs(IConnection connection) => new(isRefused: false, suppliedHandle: null, alreadyConnected: true, connection);
}

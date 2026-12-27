using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What <see cref="TcpConnector" /> hands <see cref="QuicDialer" /> once the host has resolved:
/// the target, where it resolved to, when the connect began and resolved, the connect timeout,
/// the number the connection is reported with and what its UDP sockets bind to.
/// </summary>
/// <param name="Target">The target as the URL names it; its host is the one TLS verifies and curl's failure lines name.</param>
/// <param name="DestinationHost">The host dialled, which a <c>--connect-to</c> mapping may have changed.</param>
/// <param name="Port">The port dialled, which a <c>--connect-to</c> mapping may have changed.</param>
/// <param name="Addresses">The resolved addresses, in the order they are tried; never empty.</param>
/// <param name="Started">The timestamp the connect began at.</param>
/// <param name="NameResolved">The timestamp the host resolved at.</param>
/// <param name="ConnectTimeout">The <c>--connect-timeout</c>, or <see langword="null" /> for QUIC's 10-second handshake timeout.</param>
/// <param name="ConnectionNumber">The number the connection is reported with.</param>
/// <param name="LocalBinding">
/// Chooses the local address each UDP socket binds and gives its ports (<c>--interface</c>, <c>--local-port</c>,
/// BL-1025), or <see langword="null" /> to bind any address on an ephemeral port.
/// </param>
/// <param name="IsConnectLimitMaxTime">
/// Whether <paramref name="ConnectTimeout" /> is a <c>-m</c> that runs out before <c>--connect-timeout</c>, which
/// decides the text of the exit 28 message (BL-6808).
/// </param>
internal sealed record QuicDialRequest(
    ConnectTarget Target,
    string DestinationHost,
    int Port,
    IReadOnlyList<IPAddress> Addresses,
    long Started,
    long NameResolved,
    TimeSpan? ConnectTimeout,
    long ConnectionNumber,
    LocalBindingAddressChooser? LocalBinding = null,
    bool IsConnectLimitMaxTime = false)
{
    /// <summary>Gets whether a <c>--connect-to</c> mapping, or an alternative service, chose the destination.</summary>
    public bool IsMapped { get; init; }

    /// <summary>
    /// Gets how curl's closing line of a failed connect begins: <c>Failed to connect to &lt;host&gt;:&lt;port&gt;</c>, with <c> via</c> and
    /// the destination when it is mapped (BL-7332).
    /// </summary>
    public string FailedToConnect => $"Failed to connect to {Target.Host}:{Target.Port}{(IsMapped ? $" via {DestinationHost}:{Port}" : string.Empty)}";

    /// <summary>
    /// Gets the <c>--connect-timeout</c> given, or <see langword="null" /> when none was: under a <c>-m</c> it says
    /// whether ngtcp2's 10-second handshake timeout still applies (BL-7354).
    /// </summary>
    public TimeSpan? GivenConnectTimeout { get; init; }

    /// <summary>Gets whether the handshake runs inside a CONNECT-UDP tunnel, whose failures curl words as their own (BL-7394).</summary>
    public bool IsThroughTunnel { get; init; }

    /// <summary>Gets what this attempt shares with the others racing it; a dial of one channel has its own.</summary>
    public QuicRaceReport Race { get; init; } = new(1);

    /// <summary>Gets how long after one address is dialled the next is dialled beside it (<c>--happy-eyeballs-timeout-ms</c>).</summary>
    public TimeSpan HappyEyeballsTimeout { get; init; } = TcpConnector.DefaultHappyEyeballsTimeout;
}

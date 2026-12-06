using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Carries datagrams through a SOCKS5 proxy's UDP relay (RFC 1928 section 7): each datagram sent goes to the relay
/// behind the association's header (<see cref="Socks5UdpAssociation.DatagramHeader" />), and each one received from
/// the relay is handed over without its header.
/// </summary>
/// <remarks>
/// The association has one destination, so every datagram is sent to it whatever destination is given and arrives
/// from <see cref="ServerEndPoint" />, the relay's. A datagram that does not come from the relay, is too short for its
/// header, has a reserved byte other than 0, an unknown address type, or a <c>FRAG</c> other than 0 is dropped, as
/// section 7 says a client that does not reassemble fragments drops one. A payload longer than the buffer is cut to
/// it, as a UDP socket's receive cuts a datagram. The association lives as long as the control connection (section 6),
/// so disposing the channel disposes both the relay's socket and the control connection.
/// </remarks>
/// <param name="control">The TCP connection the UDP ASSOCIATE request went on.</param>
/// <param name="relay">The UDP channel whose datagrams go to the relay.</param>
/// <param name="datagramHeader">The header every datagram sent carries.</param>
internal sealed class Socks5UdpRelayChannel(IConnection control, IDatagramChannel relay, byte[] datagramHeader) : IDatagramChannel
{
    // The longest header a relay may put on a datagram: RSV, FRAG, ATYP 3, a 255-byte name and the port.
    private const int LongestHeaderLength = 3 + 1 + 1 + 255 + 2;

    private int _disposed;

    /// <inheritdoc />
    public EndPoint ServerEndPoint => relay.ServerEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => relay.LocalEndPoint;

    /// <summary>
    /// Gives the length of the header at the start of <paramref name="datagram" />, a datagram the relay sent, or
    /// <see langword="null" /> for one to drop: shorter than its header, a reserved byte other than 0, a <c>FRAG</c>
    /// other than 0, or an address type other than IPv4 (1), a host name (3) or IPv6 (4).
    /// </summary>
    /// <param name="datagram">The datagram as the relay sent it.</param>
    /// <returns>The header's length, or <see langword="null" />.</returns>
    internal static int? HeaderLengthOf(ReadOnlySpan<byte> datagram)
    {
        if (datagram.Length < 5 || datagram[..3].IndexOfAnyExcept((byte)0) >= 0)
        {
            return null;
        }

        return HeaderLengthFor(datagram[3], datagram[4]) is { } length && length <= datagram.Length ? length : null;
    }

    // The header's length for an address type, given the byte after it (a host name's length): null for an unknown type.
    private static int? HeaderLengthFor(byte addressType, byte fifthByte) => addressType switch
    {
        1 => 4 + 4 + 2,
        3 => 4 + 1 + fifthByte + 2,
        4 => 4 + 16 + 2,
        _ => null,
    };

    /// <inheritdoc />
    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) =>
        relay.SendAsync((byte[])[.. datagramHeader, .. datagram.Span], relay.ServerEndPoint, cancellationToken);

    /// <inheritdoc />
    public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var received = new byte[LongestHeaderLength + buffer.Length];
        while (true)
        {
            var datagram = await relay.ReceiveAsync(received, cancellationToken).ConfigureAwait(false);
            var bytes = received.AsSpan(0, datagram.Length);
            if (Equals(datagram.RemoteEndPoint, relay.ServerEndPoint) && HeaderLengthOf(bytes) is { } headerLength)
            {
                var payload = bytes[headerLength..];
                var length = Math.Min(payload.Length, buffer.Length);
                payload[..length].CopyTo(buffer.Span);
                return new DatagramReceived(length, ServerEndPoint);
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>A second dispose does nothing.</remarks>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await relay.DisposeAsync().ConfigureAwait(false);
            await control.DisposeAsync().ConfigureAwait(false);
        }
    }
}

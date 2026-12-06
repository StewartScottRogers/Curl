using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking.Fakes;

/// <summary>
/// An <see cref="IDatagramChannel" /> standing where the UDP socket to a SOCKS5 proxy's relay would be: it records every
/// datagram sent and where to, and answers each receive with the next scripted datagram and its source, then fails the
/// receive as a closed socket does.
/// </summary>
/// <param name="serverEndPoint">The relay's address and port.</param>
/// <param name="received">The datagrams the relay sends, each with the end point it comes from.</param>
public sealed class ScriptedRelayDatagramChannel(IPEndPoint serverEndPoint, params (byte[] Datagram, EndPoint From)[] received) : IDatagramChannel
{
    private int _nextReceived;

    /// <inheritdoc />
    public EndPoint ServerEndPoint { get; } = serverEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 50001);

    /// <summary>Gets every datagram sent, with where it was sent to, in order.</summary>
    public List<(byte[] Datagram, EndPoint To)> Sent { get; } = [];

    /// <summary>Gets how many times the channel was disposed.</summary>
    public int DisposeCount { get; private set; }

    /// <inheritdoc />
    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
    {
        Sent.Add((datagram.ToArray(), destination));
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (_nextReceived == received.Length)
        {
            throw new ObjectDisposedException(nameof(ScriptedRelayDatagramChannel));
        }

        var (datagram, from) = received[_nextReceived++];
        datagram.CopyTo(buffer);
        return ValueTask.FromResult(new DatagramReceived(datagram.Length, from));
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        return ValueTask.CompletedTask;
    }
}

using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using Curl.Extension.WireGuard.IpStack;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>
/// One local TCP or UDP port of a <see cref="WireGuardSharedTunnel" />, held by one connection: it sends into the tunnel
/// and receives only the packets the peer sent to it. Closing it gives the port, and the connection's hold on the
/// tunnel, back once.
/// </summary>
/// <param name="tunnel">The tunnel the packets go through.</param>
/// <param name="protocol">The IP protocol number: TCP or UDP.</param>
/// <param name="number">The local port number, which no other holder of the tunnel has for that protocol.</param>
/// <param name="release">Gives the port and the hold on the tunnel back.</param>
internal sealed class WireGuardTunnelPort(IIpPacketChannel tunnel, byte protocol, int number, Func<WireGuardTunnelPort, ValueTask> release) : IIpPacketChannel, IAsyncDisposable
{
    /// <summary>How many received packets wait for the connection to read them; one more is dropped, as a full socket buffer drops it.</summary>
    public const int ReceiveBacklog = 1024;

    private readonly Channel<ReadOnlyMemory<byte>> received = Channel.CreateBounded<ReadOnlyMemory<byte>>(new BoundedChannelOptions(ReceiveBacklog) { FullMode = BoundedChannelFullMode.DropWrite });

    private int released;

    /// <summary>Gets the IP protocol number.</summary>
    public byte Protocol => protocol;

    /// <summary>Gets the local port number.</summary>
    public int Number => number;

    /// <summary>Hands over a packet the peer sent to this port.</summary>
    /// <param name="packet">The IP packet.</param>
    public void Deliver(ReadOnlyMemory<byte> packet) => received.Writer.TryWrite(packet);

    /// <summary>Ends receiving: once the packets already here are read, <see cref="ReceiveAsync" /> throws <paramref name="failure" />.</summary>
    /// <param name="failure">Why the tunnel is gone.</param>
    public void Fail(Exception failure) => received.Writer.TryComplete(failure);

    /// <inheritdoc />
    /// <exception cref="ObjectDisposedException">The port was closed.</exception>
    public ValueTask SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref released) != 0, this);
        return tunnel.SendAsync(packet, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>> ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await received.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException closed)
        {
            // Every completion names its reason; the connection reports that, not the queue it came through.
            ExceptionDispatchInfo.Throw(closed.InnerException!);
            throw;
        }
    }

    /// <summary>Gives the port and the connection's hold on the tunnel back; a second call does nothing, so it never gives another connection's back.</summary>
    /// <returns>A task that completes when they are given back.</returns>
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref released, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        Fail(new ObjectDisposedException(nameof(WireGuardTunnelPort)));
        return release(this);
    }
}

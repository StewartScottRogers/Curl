using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.IpStack;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>
/// One tunnel to one peer with every connection that travels through it: one UDP socket, one handshake and one
/// <see cref="WireGuardPacketTunnel" />. One loop reads the socket and hands each packet to the
/// <see cref="WireGuardTunnelPort" /> it is addressed to. When the socket or the session fails, the loop ends, the keys
/// are zeroed, the socket is closed and every connection still in the tunnel gets the failure.
/// <see cref="WireGuardSharedTunnels" /> counts its holders and closes it.
/// </summary>
/// <param name="identity">What <see cref="WireGuardSharedTunnels" /> finds the tunnel by.</param>
/// <param name="wireGuardInterface">The configuration's interface.</param>
/// <param name="peer">The peer cryptokey routing picked.</param>
/// <param name="opener">Opens the UDP socket to the peer.</param>
/// <param name="timeProvider">The clock the handshake and the tunnel's timers run on.</param>
/// <param name="random">The randomness for the handshakes and the local ports.</param>
/// <param name="ended">Called once the tunnel cannot take another connection, before any holder learns why.</param>
/// <param name="idled">Called when the idle timer runs out.</param>
internal sealed class WireGuardSharedTunnel(
    string identity,
    WireGuardInterface wireGuardInterface,
    WireGuardPeer peer,
    IWireGuardUdpOpener opener,
    TimeProvider timeProvider,
    RandomNumberGenerator random,
    Action<WireGuardSharedTunnel> ended,
    Action<WireGuardSharedTunnel> idled)
{
    /// <summary>The first port of the dynamic range (RFC 6335 section 6).</summary>
    public const int FirstEphemeralPort = 49152;

    private const int DestinationPortOffset = 2;

    private readonly Lock portsLock = new();

    private readonly Dictionary<(byte Protocol, int Number), WireGuardTunnelPort> ports = [];

    private readonly CancellationTokenSource openingCancellation = new();

    private Task? opening;

    private WireGuardPacketTunnel? packets;

    private Task receiving = Task.CompletedTask;

    private Exception? failure;

    private ITimer? idleTimer;

    private volatile bool isOpen;

    /// <summary>Gets what <see cref="WireGuardSharedTunnels" /> finds the tunnel by.</summary>
    public string Identity => identity;

    /// <summary>Gets a value indicating whether the handshake is done and the tunnel has not failed or been closed since.</summary>
    public bool IsOpen => isOpen;

    /// <summary>Gets or sets how many connections hold the tunnel or wait for its handshake; <see cref="WireGuardSharedTunnels" /> guards it.</summary>
    public int Holders { get; set; }

    /// <summary>Has the tunnel called idle after <paramref name="idleTime" />; <see cref="WireGuardSharedTunnels" /> guards the timer.</summary>
    /// <param name="idleTime">How long nothing may hold it.</param>
    public void StartIdleTimer(TimeSpan idleTime) =>
        idleTimer = timeProvider.CreateTimer(_ => idled(this), null, idleTime, Timeout.InfiniteTimeSpan);

    /// <summary>Stops the timer <see cref="StartIdleTimer" /> started, if any.</summary>
    public void StopIdleTimer()
    {
        idleTimer?.Dispose();
        idleTimer = null;
    }

    /// <summary>Opens the UDP socket and runs the handshake, once, whoever asks first.</summary>
    /// <returns>A task that completes when the tunnel is open, and fails for every caller when it cannot be opened.</returns>
    public Task OpenAsync()
    {
        TaskCompletionSource claim = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (Interlocked.CompareExchange(ref opening, claim.Task, null) is { } started)
        {
            return started;
        }

        _ = OpenForAsync(claim);
        return claim.Task;
    }

    /// <summary>Gives a local port no other connection in the tunnel has.</summary>
    /// <param name="protocol">The IP protocol number: TCP or UDP.</param>
    /// <param name="release">Gives the port's hold on the tunnel back.</param>
    /// <returns>The port.</returns>
    /// <exception cref="IOException">The tunnel failed after it opened.</exception>
    public WireGuardTunnelPort TakePort(byte protocol, Func<ValueTask> release)
    {
        lock (portsLock)
        {
            if (failure is not null)
            {
                throw new IOException(failure.Message, failure);
            }

            int number;
            do
            {
                number = RandomEphemeralPort();
            }
            while (ports.ContainsKey((protocol, number)));

            WireGuardTunnelPort port = new(packets!, protocol, number, returned => GiveBackAsync(returned, release));
            ports.Add((protocol, number), port);
            return port;
        }
    }

    /// <summary>Stops a handshake still running, or ends the session: zeroes its keys and closes the socket.</summary>
    /// <returns>A task that completes when the socket is closed.</returns>
    public async Task CloseAsync()
    {
        await openingCancellation.CancelAsync().ConfigureAwait(false);
        await OpenAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        packets?.Dispose();
        await receiving.ConfigureAwait(false);
        openingCancellation.Dispose();
    }

    private static ValueTask CloseSocketAsync(IWireGuardUdpChannel? udp) => udp?.DisposeAsync() ?? ValueTask.CompletedTask;

    private async Task OpenForAsync(TaskCompletionSource claim)
    {
        IWireGuardUdpChannel? udp = null;
        try
        {
            udp = await opener.OpenAsync(peer.Endpoint!, openingCancellation.Token).ConfigureAwait(false);
            packets = await WireGuardPacketTunnel.OpenAsync(wireGuardInterface, peer, udp, timeProvider, random, openingCancellation.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            ended(this);
            await CloseSocketAsync(udp).ConfigureAwait(false);
            claim.SetException(exception);
            return;
        }

        isOpen = true;
        receiving = ReceiveAsync(udp, packets);
        claim.SetResult();
    }

    private async Task ReceiveAsync(IWireGuardUdpChannel udp, WireGuardPacketTunnel tunnel)
    {
        Exception reason;
        try
        {
            while (true)
            {
                Deliver(await tunnel.ReceiveAsync(CancellationToken.None).ConfigureAwait(false));
            }
        }
        catch (Exception exception)
        {
            reason = exception;
        }

        isOpen = false;
        ended(this);
        tunnel.Dispose();
        await udp.DisposeAsync().ConfigureAwait(false);
        FailPorts(reason);
    }

    private void FailPorts(Exception reason)
    {
        WireGuardTunnelPort[] held;
        lock (portsLock)
        {
            failure = reason;
            held = [.. ports.Values];
        }

        foreach (WireGuardTunnelPort port in held)
        {
            port.Fail(reason);
        }
    }

    /// <summary>Hands <paramref name="bytes" /> to the port it is addressed to; a packet for no port, or that is not a sound IP packet, is dropped.</summary>
    private void Deliver(ReadOnlyMemory<byte> bytes)
    {
        if (!IpPacketCodec.TryParse(bytes.Span, out IpPacket? packet) || packet!.Payload.Length < DestinationPortOffset + sizeof(ushort))
        {
            return;
        }

        int number = BinaryPrimitives.ReadUInt16BigEndian(packet.Payload.AsSpan(DestinationPortOffset));
        WireGuardTunnelPort? port;
        lock (portsLock)
        {
            port = ports.GetValueOrDefault((packet.Protocol, number));
        }

        port?.Deliver(bytes);
    }

    private ValueTask GiveBackAsync(WireGuardTunnelPort port, Func<ValueTask> release)
    {
        lock (portsLock)
        {
            ports.Remove((port.Protocol, port.Number));
        }

        return release();
    }

    private int RandomEphemeralPort()
    {
        byte[] bytes = new byte[sizeof(ushort)];
        random.GetBytes(bytes);
        return FirstEphemeralPort + (BinaryPrimitives.ReadUInt16BigEndian(bytes) % (IPEndPoint.MaxPort + 1 - FirstEphemeralPort));
    }
}

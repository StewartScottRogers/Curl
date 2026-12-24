using System.Net.Sockets;
using System.Security.Cryptography;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.IpStack;
using Curl.Extension.WireGuard.Noise;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>
/// The inside of the tunnel the IP stack sends and receives over (whitepaper section 5.4.6): each IP packet sent is
/// sealed into a transport data message, and each datagram received is opened, keeping only the packets and dropping
/// keepalives, other messages and anything that fails to open. Any number of connections may send at once; one reader
/// receives. It keeps the session alive as sections 6.2, 6.4 and 6.5 say: once the sending session
/// <see cref="WireGuardTransportSession.NeedsRekey" />, a send also sends a new initiation, sent again every
/// Rekey-Timeout for Rekey-Attempt-Time; the response moves sending to the new session and is confirmed with a message
/// under it, and the old session still opens what the peer sealed under it. A packet sent when the keys seal no more
/// waits for that response; when none comes, the tunnel fails for everyone in it. A keepalive goes out
/// Keepalive-Timeout after a packet arrived with nothing sent since, and after every <c>PersistentKeepalive</c> seconds
/// without traffic.
/// </summary>
internal sealed class WireGuardPacketTunnel : IIpPacketChannel, IDisposable
{
    /// <summary>Section 6.1's Keepalive-Timeout.</summary>
    public static readonly TimeSpan KeepaliveTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How many packets wait for a new session, as Linux's WireGuard keeps; one more drops the oldest.</summary>
    public const int MaximumWaitingPackets = 128;

    private readonly Lock stateLock = new();

    private readonly IWireGuardDatagramChannel channel;

    private readonly WireGuardHandshakeInitiator initiator;

    private readonly TimeSpan persistentKeepaliveInterval;

    private readonly ITimer passiveKeepalive;

    private readonly ITimer persistentKeepalive;

    private readonly ITimer rekeyRetransmission;

    private readonly Queue<byte[]> waitingPackets = [];

    private readonly CancellationTokenSource failureSignal = new();

    private readonly CancellationToken failed;

    private WireGuardTransportSession current;

    private WireGuardTransportSession? previous;

    private Exception? failure;

    private int rekeyInitiations;

    private bool passiveKeepaliveArmed;

    /// <summary>Starts the tunnel on the session the first handshake gave.</summary>
    /// <param name="channel">The datagram path to the peer.</param>
    /// <param name="session">The transport keys the handshake gave.</param>
    /// <param name="initiator">The initiator that gave them, which writes each rekey's initiation.</param>
    /// <param name="timeProvider">The clock the rekey and keepalive timers run on.</param>
    /// <param name="persistentKeepaliveInterval">The peer's <c>PersistentKeepalive</c>, or <see cref="Timeout.InfiniteTimeSpan" /> for none.</param>
    public WireGuardPacketTunnel(
        IWireGuardDatagramChannel channel,
        WireGuardTransportSession session,
        WireGuardHandshakeInitiator initiator,
        TimeProvider timeProvider,
        TimeSpan persistentKeepaliveInterval)
    {
        this.channel = channel;
        current = session;
        this.initiator = initiator;
        this.persistentKeepaliveInterval = persistentKeepaliveInterval;
        failed = failureSignal.Token;
        passiveKeepalive = timeProvider.CreateTimer(_ => SendKeepalive(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        persistentKeepalive = timeProvider.CreateTimer(_ => SendKeepalive(), null, persistentKeepaliveInterval, Timeout.InfiniteTimeSpan);
        rekeyRetransmission = timeProvider.CreateTimer(_ => RetransmitRekey(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Completes the handshake with <paramref name="peer" /> over <paramref name="channel" /> and starts a tunnel on its session.</summary>
    /// <param name="wireGuardInterface">The configuration's interface.</param>
    /// <param name="peer">The peer cryptokey routing picked.</param>
    /// <param name="channel">The datagram path to the peer.</param>
    /// <param name="timeProvider">The clock the handshake and the tunnel's timers run on.</param>
    /// <param name="random">The randomness for the handshakes.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The tunnel.</returns>
    /// <exception cref="TimeoutException">No response arrived within Rekey-Attempt-Time.</exception>
    public static async Task<WireGuardPacketTunnel> OpenAsync(
        WireGuardInterface wireGuardInterface,
        WireGuardPeer peer,
        IWireGuardDatagramChannel channel,
        TimeProvider timeProvider,
        RandomNumberGenerator random,
        CancellationToken cancellationToken)
    {
        WireGuardHandshakeInitiator initiator = WireGuardHandshakeInitiator.ForPeer(wireGuardInterface, peer, timeProvider, random);
        WireGuardTransportSession session = await WireGuardTunnelHandshake.ConnectAsync(initiator, channel, timeProvider, cancellationToken).ConfigureAwait(false);
        return new WireGuardPacketTunnel(channel, session, initiator, timeProvider, PersistentKeepaliveIntervalOf(peer));
    }

    /// <summary>The peer's <c>PersistentKeepalive</c> as an interval, or <see cref="Timeout.InfiniteTimeSpan" /> when it is off.</summary>
    /// <param name="peer">The peer.</param>
    /// <returns>The interval.</returns>
    public static TimeSpan PersistentKeepaliveIntervalOf(WireGuardPeer peer) =>
        peer.PersistentKeepalive is int seconds ? TimeSpan.FromSeconds(seconds) : Timeout.InfiniteTimeSpan;

    /// <inheritdoc />
    /// <remarks>An empty packet is a keepalive.</remarks>
    /// <exception cref="IOException">The tunnel failed or was closed.</exception>
    public async ValueTask SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken)
    {
        List<byte[]> datagrams = [];
        lock (stateLock)
        {
            if (failure is not null)
            {
                throw new IOException(failure.Message, failure);
            }

            SealOrKeepWaiting(packet.Span, datagrams);
            if (current.NeedsRekey && rekeyInitiations == 0)
            {
                datagrams.Add(NextRekeyInitiation());
            }

            passiveKeepaliveArmed = false;
            passiveKeepalive.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            persistentKeepalive.Change(persistentKeepaliveInterval, Timeout.InfiniteTimeSpan);
        }

        await SendDatagramsAsync(datagrams, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <exception cref="TimeoutException">A rekey that packets waited for had no response within Rekey-Attempt-Time.</exception>
    public async ValueTask<ReadOnlyMemory<byte>> ReceiveAsync(CancellationToken cancellationToken)
    {
        using CancellationTokenSource receiving = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, failed);
        while (true)
        {
            ReadOnlyMemory<byte> datagram = await ReceiveDatagramAsync(receiving.Token).ConfigureAwait(false);
            List<byte[]> answers = [];
            byte[]? packet = TakeDatagram(datagram.Span, answers);
            await SendDatagramsAsync(answers, receiving.Token).ConfigureAwait(false);
            if (packet is { Length: > 0 })
            {
                return packet;
            }
        }
    }

    /// <summary>Stops the timers, ends a receive that waits and zeroes the keys of every session.</summary>
    public void Dispose()
    {
        Fail(new ObjectDisposedException(nameof(WireGuardPacketTunnel), "The WireGuard tunnel is closed."));
        passiveKeepalive.Dispose();
        persistentKeepalive.Dispose();
        rekeyRetransmission.Dispose();
        lock (stateLock)
        {
            waitingPackets.Clear();
            current.Dispose();
            previous?.Dispose();
        }
    }

    private static byte[]? OpenWith(WireGuardTransportSession? session, ReadOnlySpan<byte> datagram) =>
        session is not null && session.TryOpen(datagram, out byte[]? packet) ? packet : null;

    /// <summary>Ends the tunnel for everyone in it: the first failure is the one each send and the receive report.</summary>
    private void Fail(Exception reason)
    {
        lock (stateLock)
        {
            failure ??= reason;
        }

        failureSignal.Cancel();
    }

    private async ValueTask<ReadOnlyMemory<byte>> ReceiveDatagramAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await channel.ReceiveAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (failed.IsCancellationRequested)
        {
            throw failure!;
        }
    }

    /// <summary>
    /// Sends <paramref name="datagrams" />. A socket error ends the tunnel for everyone in it, not just this sender: the
    /// socket is every connection's, and the system reports a peer that is gone to one call only. A datagram too large
    /// for the path concerns its sender alone.
    /// </summary>
    private async ValueTask SendDatagramsAsync(List<byte[]> datagrams, CancellationToken cancellationToken)
    {
        try
        {
            foreach (byte[] datagram in datagrams)
            {
                await channel.SendAsync(datagram, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (SocketException exception) when (exception.SocketErrorCode != SocketError.MessageSize)
        {
            Fail(exception);
            throw;
        }
    }

    /// <summary>Seals a packet, or, when the keys seal no more, keeps it for the session the rekey gives; a keepalive has nothing to keep.</summary>
    private void SealOrKeepWaiting(ReadOnlySpan<byte> packet, List<byte[]> datagrams)
    {
        if (current.CanSeal)
        {
            datagrams.Add(current.Seal(packet));
        }
        else if (!packet.IsEmpty)
        {
            if (waitingPackets.Count == MaximumWaitingPackets)
            {
                waitingPackets.Dequeue();
            }

            waitingPackets.Enqueue(packet.ToArray());
        }
    }

    /// <summary>Writes a rekey's initiation and has it sent again after Rekey-Timeout (section 6.4).</summary>
    private byte[] NextRekeyInitiation()
    {
        rekeyInitiations++;
        rekeyRetransmission.Change(WireGuardTunnelHandshake.RekeyTimeout, Timeout.InfiniteTimeSpan);
        return initiator.CreateInitiation();
    }

    /// <summary>
    /// Sends a rekey's initiation again when Rekey-Timeout passed without a response. After Rekey-Attempt-Time it gives
    /// up: the tunnel fails when a packet waits for the new session; otherwise the next send starts a new rekey.
    /// </summary>
    private void RetransmitRekey()
    {
        List<byte[]> initiations = [];
        bool packetsWaitInVain = false;
        lock (stateLock)
        {
            if (failure is not null || rekeyInitiations == 0)
            {
                return;
            }

            if (rekeyInitiations < WireGuardTunnelHandshake.MaximumAttempts)
            {
                initiations.Add(NextRekeyInitiation());
            }
            else
            {
                rekeyInitiations = 0;
                packetsWaitInVain = waitingPackets.Count > 0;
            }
        }

        if (packetsWaitInVain)
        {
            Fail(WireGuardTunnelHandshake.NoResponse());
        }

        Observe(SendDatagramsAsync(initiations, CancellationToken.None));
    }

    /// <summary>
    /// Opens a transport data message under the current or the previous session, or takes a rekey's response
    /// (moving sending to its session) or cookie reply.
    /// </summary>
    /// <param name="datagram">What the peer sent.</param>
    /// <param name="answers">Gets the messages to send back.</param>
    /// <returns>The padded packet, empty for a keepalive, or <see langword="null" /> for anything else.</returns>
    private byte[]? TakeDatagram(ReadOnlySpan<byte> datagram, List<byte[]> answers)
    {
        lock (stateLock)
        {
            if (failure is not null)
            {
                return null;
            }

            byte[]? packet = OpenWith(current, datagram) ?? OpenWith(previous, datagram);
            if (packet is not null)
            {
                NoteReceived(packet);
            }
            else if (initiator.TryConsumeResponse(datagram, out WireGuardTransportSession? next))
            {
                MoveTo(next, answers);
            }
            else
            {
                _ = initiator.TryConsumeCookieReply(datagram);
            }

            return packet;
        }
    }

    /// <summary>
    /// Moves sending to the session a rekey gave. The peer may use it only once a message under it arrives (section 5.4.5),
    /// so the packets that waited for it go out at once, or a keepalive when none did.
    /// </summary>
    private void MoveTo(WireGuardTransportSession next, List<byte[]> answers)
    {
        previous?.Dispose();
        previous = current;
        current = next;
        rekeyInitiations = 0;
        rekeyRetransmission.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (waitingPackets.Count == 0)
        {
            answers.Add(current.Seal([]));
        }

        while (waitingPackets.TryDequeue(out byte[]? waiting))
        {
            answers.Add(current.Seal(waiting));
        }
    }

    /// <summary>Arms the passive keepalive for a packet that is not itself a keepalive, and restarts the persistent one (section 6.5).</summary>
    private void NoteReceived(byte[] packet)
    {
        if (packet.Length > 0 && !passiveKeepaliveArmed)
        {
            passiveKeepaliveArmed = true;
            passiveKeepalive.Change(KeepaliveTimeout, Timeout.InfiniteTimeSpan);
        }

        persistentKeepalive.Change(persistentKeepaliveInterval, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Sends a keepalive from a timer.</summary>
    private void SendKeepalive() => Observe(SendAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None));

    /// <summary>Observes a timer's send, which nothing waits on; a failure of the socket has already ended the tunnel for those it concerns.</summary>
    private static void Observe(ValueTask sending) =>
        _ = sending.AsTask().ContinueWith(
            static task => task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
}

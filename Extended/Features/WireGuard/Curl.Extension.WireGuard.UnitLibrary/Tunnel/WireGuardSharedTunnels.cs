using System.Security.Cryptography;
using System.Text;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.Noise;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>
/// The open tunnels, one for each pair of keys and endpoint, shared by every connection to that peer (ADR-1862): a peer
/// keeps one session for a public key, so a second handshake with the same key would displace the first and stall the
/// connections in it. Connections that ask while the handshake runs wait for that one. A tunnel nothing holds stays open
/// for <see cref="IdleTime" />, so a DNS lookup and the connection after it share a handshake, and is then closed.
/// </summary>
/// <param name="opener">Opens the UDP socket to a peer.</param>
/// <param name="timeProvider">The clock the handshakes and timers run on.</param>
/// <param name="random">The randomness for the handshakes and local ports; used from several threads.</param>
internal sealed class WireGuardSharedTunnels(IWireGuardUdpOpener opener, TimeProvider timeProvider, RandomNumberGenerator random)
{
    /// <summary>
    /// How long a tunnel nothing holds stays open: Reject-After-Time, after which its keys seal nothing and the next
    /// connection needs a handshake anyway.
    /// </summary>
    public static readonly TimeSpan IdleTime = WireGuardTransportSession.RejectAfterTime;

    /// <summary>Gets the clock the tunnels run on, for the timers of the connections inside them.</summary>
    public TimeProvider TimeProvider => timeProvider;

    /// <summary>Gets the randomness the tunnels use, for the lookups made through them.</summary>
    public RandomNumberGenerator Random => random;

    private readonly Lock tunnelsLock = new();

    private readonly Dictionary<string, WireGuardSharedTunnel> tunnels = [];

    /// <summary>Gives a local port in the tunnel to <paramref name="peer" />, opening the tunnel when it is not open yet.</summary>
    /// <param name="wireGuardInterface">The configuration's interface.</param>
    /// <param name="peer">The peer cryptokey routing picked.</param>
    /// <param name="protocol">The IP protocol number: TCP or UDP.</param>
    /// <param name="cancellationToken">Stops waiting for the handshake; the handshake itself stops once nothing waits for it.</param>
    /// <returns>The port, which holds the tunnel open until it is closed.</returns>
    public async Task<WireGuardTunnelPort> OpenPortAsync(WireGuardInterface wireGuardInterface, WireGuardPeer peer, byte protocol, CancellationToken cancellationToken)
    {
        WireGuardSharedTunnel tunnel = Hold(wireGuardInterface, peer);
        Exception failure;
        try
        {
            await tunnel.OpenAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            return tunnel.TakePort(protocol, () => LetGoAsync(tunnel));
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        await LetGoAsync(tunnel).ConfigureAwait(false);
        throw failure;
    }

    /// <summary>What makes two connections share a tunnel: the same private key, peer, preshared key and endpoint, hashed so no key is kept in it.</summary>
    private static string IdentityOf(WireGuardInterface wireGuardInterface, WireGuardPeer peer)
    {
        byte[] presharedKey = peer.PresharedKey ?? [];
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(wireGuardInterface.PrivateKey);
        hash.AppendData(peer.PublicKey);
        hash.AppendData([(byte)presharedKey.Length]);
        hash.AppendData(presharedKey);
        hash.AppendData(Encoding.UTF8.GetBytes($"{peer.Endpoint!.Host} {peer.Endpoint.Port}"));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private WireGuardSharedTunnel Hold(WireGuardInterface wireGuardInterface, WireGuardPeer peer)
    {
        string identity = IdentityOf(wireGuardInterface, peer) + Guid.NewGuid();
        lock (tunnelsLock)
        {
            if (!tunnels.TryGetValue(identity, out WireGuardSharedTunnel? tunnel))
            {
                tunnel = new WireGuardSharedTunnel(identity, wireGuardInterface, peer, opener, timeProvider, random, ended => Forget(ended), CloseIfIdle);
                tunnels.Add(identity, tunnel);
            }

            tunnel.Holders++;
            tunnel.StopIdleTimer();
            return tunnel;
        }
    }

    /// <summary>
    /// Gives one hold on <paramref name="tunnel" /> back. The last one leaves an open tunnel idle, and closes one that has
    /// failed or whose handshake is still running.
    /// </summary>
    private async ValueTask LetGoAsync(WireGuardSharedTunnel tunnel)
    {
        lock (tunnelsLock)
        {
            tunnel.Holders--;
            if (tunnel.Holders > 0)
            {
                return;
            }

            if (tunnel.IsOpen)
            {
                tunnel.StartIdleTimer(IdleTime);
                return;
            }

            Forget(tunnel);
        }

        await tunnel.CloseAsync().ConfigureAwait(false);
    }

    private void CloseIfIdle(WireGuardSharedTunnel tunnel)
    {
        lock (tunnelsLock)
        {
            if (tunnel.Holders > 0 || !Forget(tunnel))
            {
                return;
            }
        }

        _ = tunnel.CloseAsync();
    }

    /// <summary>Takes <paramref name="tunnel" /> out, so the next connection to its peer opens a new one.</summary>
    /// <returns>Whether it was still in.</returns>
    private bool Forget(WireGuardSharedTunnel tunnel)
    {
        lock (tunnelsLock)
        {
            tunnel.StopIdleTimer();

            // Removes it only when it is this tunnel, not the one that replaced it.
            return ((ICollection<KeyValuePair<string, WireGuardSharedTunnel>>)tunnels).Remove(new(tunnel.Identity, tunnel));
        }
    }
}

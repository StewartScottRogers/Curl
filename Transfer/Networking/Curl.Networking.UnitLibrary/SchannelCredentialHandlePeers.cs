using System.Globalization;
using System.Net;

namespace Curl.Networking;

/// <summary>
/// The peers a TLS provider has begun a handshake with in the Schannel build, which keeps one credential handle for each and
/// says on the next handshake to it that it uses that one again, as curl's <c>schannel_connect_step1</c> does (CGR-290).
/// </summary>
internal sealed class SchannelCredentialHandlePeers
{
    private readonly HashSet<string> _peers = [];

    /// <summary>Tells whether a handshake to the peer was begun before, and remembers the peer.</summary>
    /// <param name="targetHost">The host the handshake is for, in any case.</param>
    /// <param name="remoteEndPoint">The address the connection leads to.</param>
    /// <param name="isProxy">Whether the peer is an HTTPS proxy.</param>
    /// <returns>Whether the peer's credential handle is used again.</returns>
    internal bool HoldsOrAdds(string targetHost, EndPoint? remoteEndPoint, bool isProxy)
    {
        var peer = string.Create(CultureInfo.InvariantCulture, $"{isProxy}|{targetHost.ToLowerInvariant()}|{remoteEndPoint}");
        lock (_peers)
        {
            return !_peers.Add(peer);
        }
    }
}

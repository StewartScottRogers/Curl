using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Decides what curl 8.24.0 makes of a proxy that closes the connection before its reply to a CONNECT, or the
/// reply's ignored body, has ended (measured on Windows and Linux, BL-7096, STD-564). A <c>407</c> that offers a
/// scheme curl knows, to a CONNECT that carried a <c>Proxy-Authorization</c> line, is taken as a refusal like any other:
/// <see cref="ClosedMessage" />, then a new connection when there is an answer, else exit 7. Any other is
/// <see cref="HttpProxyTunnel.ConnectAbortedMessage" />, exit 56.
/// </summary>
internal static class ProxyConnectClosure
{
    /// <summary>The <c>-v</c> line curl writes when the close is taken as a refusal.</summary>
    internal const string ClosedMessage = "Proxy CONNECT connection closed";

    private static readonly string[] _knownSchemes = ["Basic", "Digest", "Negotiate", "Bearer"];

    /// <summary>
    /// Gives <paramref name="reply" /> with the message that fits its connection closing early, and, when the proxy
    /// closed inside the head of a reply taken as a refusal, without the failure.
    /// </summary>
    /// <param name="reply">The reply as read.</param>
    /// <param name="request">The CONNECT's request head as sent.</param>
    /// <param name="authorization">The <c>Proxy-Authorization</c> value curl itself sent, or <see langword="null" />.</param>
    /// <param name="holdsDigestNonce">Whether an earlier CONNECT for this tunnel was answered with Digest.</param>
    /// <returns>The judged reply.</returns>
    internal static HttpProxyTunnelReply Judge(HttpProxyTunnelReply reply, ReadOnlySpan<byte> request, string? authorization, bool holdsDigestNonce = false)
    {
        if (reply.StatusCode != 407 || !CarriesProxyAuthorization(request) || !LeavesASchemeAvailable(reply.ProxyAuthenticate, authorization, holdsDigestNonce))
        {
            return reply;
        }

        return reply.HeadWasCutByClose
            ? new(reply.StatusCode, null)
            {
                ProxyAuthenticate = reply.ProxyAuthenticate,
                Head = reply.Head,
                HeadWasCutByClose = true,
                MessageWhenClosed = ClosedMessage,
            }
            : reply with { MessageWhenClosed = ClosedMessage };
    }

    // The CONNECT's own line or one from --proxy-header, an empty one included.
    private static bool CarriesProxyAuthorization(ReadOnlySpan<byte> request) =>
        Encoding.Latin1.GetString(request).Contains("\r\nProxy-Authorization:", StringComparison.OrdinalIgnoreCase);

    // curl goes through the challenges in order: one it knows makes its scheme available, and one that draws the
    // "authentication problem" line leaves none.
    private static bool LeavesASchemeAvailable(IReadOnlyList<string> proxyAuthenticate, string? authorization, bool holdsDigestNonce)
    {
        var refusedSchemes = ConnectTunnelVerboseLines.RefusedSchemes(authorization, DigestStaleChallenge.IsOfferedIn(proxyAuthenticate), holdsDigestNonce);
        var available = false;
        foreach (var challenge in proxyAuthenticate.SelectMany(value => value.Split(',')))
        {
            if (Array.Find(_knownSchemes, scheme => ConnectTunnelVerboseLines.Offers(challenge.Trim(), scheme)) is { } offered)
            {
                available = !refusedSchemes.Contains(offered);
            }
        }

        return available;
    }
}

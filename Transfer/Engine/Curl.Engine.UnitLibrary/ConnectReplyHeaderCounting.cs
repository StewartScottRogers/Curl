namespace Curl.Engine;

/// <summary>
/// Until when a transfer counts the header lines of the proxy's last CONNECT reply in <c>%{num_headers}</c>
/// (ADR-2037). A reply that opened no tunnel is counted under every value but <see cref="Never" />.
/// </summary>
internal enum ConnectReplyHeaderCounting
{
    /// <summary>The lines stay counted until the transfer has headers of its own.</summary>
    UntilOwnHeaders,

    /// <summary>The lines are counted no more once the tunnel is open.</summary>
    UntilTunnelOpens,

    /// <summary>The lines are counted no more once the server has sent a line through the open tunnel.</summary>
    UntilServerReplies,

    /// <summary>The lines are never counted: <c>--suppress-connect-headers</c>.</summary>
    Never,
}

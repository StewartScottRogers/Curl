namespace Curl.Engine;

/// <summary>Gives the <see cref="ConnectReplyHeaderCounting" /> curl 8.24.0 keeps for a URL scheme.</summary>
internal static class ConnectReplyHeaderCountingRule
{
    /// <summary>
    /// Gives how a scheme counts a CONNECT reply's header lines, measured on Windows and Linux with a tunnel that
    /// closes, stays silent or serves (BL-7510, BL-7587). For the TLS forms of a scheme only the time until the
    /// handshake ends was measured; they follow their scheme.
    /// </summary>
    /// <param name="scheme">The URL's scheme, in lower case.</param>
    /// <returns>Until when the lines are counted.</returns>
    internal static ConnectReplyHeaderCounting Of(string scheme) => scheme switch
    {
        "gopher" or "gophers" => ConnectReplyHeaderCounting.UntilTunnelOpens,
        "ftp" or "ftps" or "imap" or "imaps" or "pop3" or "pop3s" or "smtp" or "smtps" => ConnectReplyHeaderCounting.UntilServerReplies,
        _ => ConnectReplyHeaderCounting.UntilOwnHeaders,
    };
}

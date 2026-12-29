namespace Curl.Engine;

/// <summary>Gives the <see cref="ConnectReplyHeaderCounting" /> curl 8.24.0 keeps for a URL scheme.</summary>
internal static class ConnectReplyHeaderCountingRule
{
    private static readonly string[] SchemesCountingUntilTunnelOpens = ["gopher", "gophers"];

    private static readonly string[] SchemesCountingUntilServerReplies = ["ftp", "ftps", "imap", "imaps", "pop3", "pop3s", "smtp", "smtps"];

    /// <summary>
    /// Gives how a scheme counts a CONNECT reply's header lines, measured on Windows and Linux with a tunnel that
    /// closes, stays silent or serves (BL-7510, BL-7587). For the TLS forms of a scheme only the time until the
    /// handshake ends was measured; they follow their scheme.
    /// </summary>
    /// <param name="scheme">The URL's scheme, in lower case.</param>
    /// <returns>Until when the lines are counted.</returns>
    internal static ConnectReplyHeaderCounting Of(string scheme) =>
        SchemesCountingUntilTunnelOpens.Contains(scheme) ? ConnectReplyHeaderCounting.UntilTunnelOpens
        : SchemesCountingUntilServerReplies.Contains(scheme) ? ConnectReplyHeaderCounting.UntilServerReplies
        : ConnectReplyHeaderCounting.UntilOwnHeaders;
}

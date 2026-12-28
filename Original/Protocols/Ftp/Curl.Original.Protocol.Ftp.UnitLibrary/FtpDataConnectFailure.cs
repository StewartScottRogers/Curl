namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Rewrites the connector's failure for a passive data connection into curl 8.21.0's form,
/// which names the control connection's host and port and then the data address after
/// <c>via</c>: <c>Failed to connect to 127.0.0.1:47707 via 127.0.0.2:1 after 2196 ms: Could
/// not connect to server</c> (measured, BL-904).
/// </summary>
/// <param name="DialedHost">
/// The host the data connection was dialled on, which the connector's message names and curl names after <c>via</c>:
/// the control connection's peer, or the <c>227</c> address under <c>--no-ftp-skip-pasv-ip</c>.
/// </param>
/// <param name="Port">The data port.</param>
/// <param name="Control">The control connection's host and port, as its connect named them.</param>
internal sealed record FtpDataConnectFailure(string DialedHost, int Port, FtpControlConnectionName Control)
{
    /// <summary>
    /// Names the control connection and the data address in a message that begins
    /// <c>Failed to connect to &lt;dialled host&gt;:&lt;port&gt; </c>, followed by <c>after</c>, or by <c>via</c> and the
    /// host a <c>--connect-to</c> entry gave, which is then the one named (measured with curl 8.24.0, STD-627); any other
    /// message (a name that cannot be resolved, a proxy's failure) is returned as it is.
    /// </summary>
    /// <param name="message">The connector's message.</param>
    /// <returns>curl's message.</returns>
    internal string Rewrite(string message)
    {
        // The connector's message leaves out a scoped address's zone.
        string named = $"{DialedHost.Split('%')[0]}:{Port}";
        string dialed = $"Failed to connect to {named} ";
        if (!message.StartsWith(dialed, StringComparison.Ordinal))
        {
            return message;
        }

        string rest = message[dialed.Length..];
        string via = rest.StartsWith("via ", StringComparison.Ordinal) ? string.Empty : $"via {named} ";
        return $"Failed to connect to {Control.Host}:{Control.Port} {via}{rest}";
    }
}

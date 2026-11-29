using System.Collections.Frozen;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// The curl tool's rule for the <c>--proxy-header</c> lines of a <c>CONNECT</c> request: it sets them
/// for a transfer whose URL is <c>http</c> or <c>https</c>, not for one of curl's other schemes, so a
/// tunnel such a transfer opens carries only curl's own headers (ADR-1511). The URL that counts is the
/// transfer's first, whatever scheme a redirect leads to.
/// </summary>
internal static class ToolConnectHeaderRule
{
    private static readonly FrozenSet<string> CurlSchemesGivenNoProxyHeaders = FrozenSet.ToFrozenSet(
    [
        "dict",
        "file",
        "ftp",
        "ftps",
        "gopher",
        "gophers",
        "imap",
        "imaps",
        "ldap",
        "ldaps",
        "mqtt",
        "mqtts",
        "pop3",
        "pop3s",
        "rtsp",
        "scp",
        "sftp",
        "smb",
        "smbs",
        "smtp",
        "smtps",
        "telnet",
        "tftp",
        "ws",
        "wss",
    ]);

    /// <summary>
    /// The proxy a transfer's connections tunnel through, marked to send no custom <c>CONNECT</c> headers
    /// when the transfer's URL is of one of curl's schemes other than <c>http</c> and <c>https</c>. A URL
    /// of a scheme curl does not serve (an extension's) keeps them.
    /// </summary>
    /// <param name="transferUrl">The transfer's first URL.</param>
    /// <param name="proxy">The proxy chosen, for this URL or a redirect hop's, or <see langword="null" /> to connect directly.</param>
    /// <returns>The proxy to connect through, or <see langword="null" />.</returns>
    internal static ProxyEndpoint? ProxyForTransferOf(CurlUrl transferUrl, ProxyEndpoint? proxy) =>
        proxy is not null && CurlSchemesGivenNoProxyHeaders.Contains(transferUrl.Scheme)
            ? proxy with { SendsNoCustomConnectHeaders = true }
            : proxy;
}

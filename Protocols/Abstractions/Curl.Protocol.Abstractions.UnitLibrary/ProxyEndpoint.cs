namespace Curl.Protocol.Abstractions;

/// <summary>
/// The proxy already chosen for a URL: its kind, where it is, and the credential to
/// present to it (ADR-0014).
/// </summary>
/// <param name="Kind">The kind of proxy, which decides how a tunnel through it is opened.</param>
/// <param name="Host">The proxy's host name or address literal. Never empty or whitespace.</param>
/// <param name="Port">The proxy's TCP port, from 0 to 65535; port 0 is kept so the connect fails with exit 7, as curl's does (BL-3172).</param>
/// <param name="Credential">
/// The user name and password from <c>-U</c>/<c>--proxy-user</c>, else from the proxy
/// URL's user information, or <see langword="null" /> when neither is present.
/// </param>
/// <remarks>
/// <see cref="Host" /> and <see cref="Port" /> are validated exactly as
/// <see cref="ConnectTarget" /> validates its own and have no <c>init</c> accessor, so a
/// <c>with</c> expression cannot produce an endpoint that skipped the checks.
/// </remarks>
/// <exception cref="ArgumentNullException"><paramref name="Host" /> is <see langword="null" />.</exception>
/// <exception cref="ArgumentException"><paramref name="Host" /> is empty or whitespace.</exception>
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="Port" /> is negative or greater than 65535.
/// </exception>
public sealed record ProxyEndpoint(
    ProxyKind Kind,
    string Host,
    int Port,
    System.Net.NetworkCredential? Credential)
{
    /// <summary>
    /// Gets the proxy's host; never empty or whitespace.
    /// </summary>
    public string Host { get; } = RequireHost(Host);

    /// <summary>
    /// Gets the proxy's TCP port, from 0 to 65535; port 0 is kept so the connect fails with exit 7, as curl's does (BL-3172).
    /// </summary>
    public int Port { get; } = RequirePort(Port);

    /// <summary>
    /// Gets the Unix domain socket a SOCKS proxy is reached over in place of <see cref="Host" />
    /// and <see cref="Port" />, as curl reads <c>socks5h://localhost/path/to/sock</c> since 7.84.0;
    /// <see langword="null" /> to dial the host and port.
    /// </summary>
    public string? UnixSocketPath { get; init; }

    /// <summary>
    /// Gets a value indicating whether a CONNECT or CONNECT-UDP request that opens a tunnel through this
    /// proxy leaves out every custom header line the connector was built with (<c>--proxy-header</c>), so it
    /// carries only curl's own; <see langword="false" />, the default, to send them.
    /// </summary>
    /// <remarks>
    /// The curl tool gives libcurl no proxy headers for a transfer whose URL is, say, <c>ftp</c> or
    /// <c>smtp</c>, while one connector serves every URL of its option group, so the transfer's proxy says so
    /// (ADR-1511).
    /// </remarks>
    public bool SendsNoCustomConnectHeaders { get; init; }

    /// <summary>
    /// Gets a value indicating whether a CONNECT or CONNECT-UDP request through this proxy leaves out
    /// every custom header line that names <c>Authorization</c> or <c>Cookie</c> (<c>--proxy-header</c>),
    /// as curl withholds them from the tunnel a redirect to another host opens unless
    /// <c>--location-trusted</c> is set (STD-302, BL-6434); <see langword="false" />, the default, to send them.
    /// </summary>
    public bool WithholdsCredentialConnectHeaders { get; init; }

    /// <summary>Gives this proxy under another host name: the Punycode of a name that is not ASCII (BL-7406).</summary>
    /// <param name="host">The host name or address literal.</param>
    /// <returns>The proxy, everything but its host unchanged.</returns>
    /// <exception cref="ArgumentException"><paramref name="host" /> is empty or whitespace.</exception>
    public ProxyEndpoint WithHost(string host) => new(Kind, host, Port, Credential)
    {
        UnixSocketPath = UnixSocketPath,
        SendsNoCustomConnectHeaders = SendsNoCustomConnectHeaders,
        WithholdsCredentialConnectHeaders = WithholdsCredentialConnectHeaders,
    };

    private static string RequireHost(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host, nameof(Host));

        return host;
    }

    private static int RequirePort(int port)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(port, nameof(Port));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535, nameof(Port));

        return port;
    }
}

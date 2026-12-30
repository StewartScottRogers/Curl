namespace Curl.Protocol.Abstractions;

/// <summary>
/// What an <see cref="IConnector" /> is asked to connect to: a host, a port, whether to
/// wrap the connection in TLS, and optionally the proxy to tunnel through (ADR-0014).
/// </summary>
/// <param name="Host">
/// The host name or address literal from the transfer's URL, or a host the protocol
/// negotiated mid-session, such as for FTP's data connection. Never empty or whitespace.
/// </param>
/// <param name="Port">The TCP port, from 0 to 65535; port 0 is kept so the connect fails with exit 7, as curl's does (BL-3172).</param>
/// <param name="UseTls">
/// <see langword="true" /> to wrap the connection in TLS before it is returned, as a
/// secure scheme such as <c>ftps://</c> or <c>ldaps://</c> requires.
/// </param>
/// <remarks>
/// <see cref="Host" /> and <see cref="Port" /> are validated when the target is built and
/// have no <c>init</c> accessor, so a <c>with</c> expression cannot produce a target that
/// skipped the checks.
/// </remarks>
/// <exception cref="ArgumentNullException"><paramref name="Host" /> is <see langword="null" />.</exception>
/// <exception cref="ArgumentException"><paramref name="Host" /> is empty or whitespace.</exception>
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="Port" /> is negative or greater than 65535.
/// </exception>
public sealed record ConnectTarget(string Host, int Port, bool UseTls)
{
    /// <summary>
    /// Gets the host to connect to; never empty or whitespace.
    /// </summary>
    public string Host { get; init => field = RequireHost(value); } = RequireHost(Host);

    /// <summary>
    /// Gets the TCP port to connect to, from 0 to 65535; port 0 is kept so the connect fails with exit 7, as curl's does (BL-3172).
    /// </summary>
    public int Port { get; init => field = RequirePort(value); } = RequirePort(Port);

    /// <summary>
    /// Gets the proxy to tunnel through to <see cref="Host" /> and <see cref="Port" />, or
    /// <see langword="null" />, the default, to connect directly.
    /// </summary>
    /// <remarks>
    /// When set, the connector connects to the proxy, opens a tunnel to <see cref="Host" />
    /// and <see cref="Port" /> through it (CONNECT for the HTTP kinds, the SOCKS handshake
    /// for the SOCKS kinds), then applies TLS over the tunnel when <see cref="UseTls" /> is
    /// <see langword="true" />.
    /// </remarks>
    public ProxyEndpoint? Proxy { get; init; }

    /// <summary>
    /// Gets the host and port <c>--connect-to</c> entries are matched against in place of
    /// <see cref="Host" /> and <see cref="Port" />, or <see langword="null" />, the default, to match those.
    /// </summary>
    /// <remarks>
    /// Set for FTP's passive data connection, which goes where its control connection went: to the peer
    /// address <see cref="Host" /> names, or, when an entry matches the control connection's host and port
    /// given here, to that entry's host. Either way the port stays <see cref="Port" />, the server's
    /// passive reply's (measured with curl 8.24.0, STD-627).
    /// </remarks>
    public (string Host, int Port)? ConnectToMatch { get; init; }

    /// <summary>
    /// Gets whether <see cref="Host" /> and <see cref="Port" /> name a forward proxy, one
    /// that is sent each request in absolute form rather than tunnelled through;
    /// <see langword="false" />, the default, when they name the origin (ADR-0050).
    /// </summary>
    /// <remarks>
    /// A connection pool keys on it, so a forward proxy connection never serves a direct
    /// request to the proxy's host, and reports a reused one as <c>with proxy</c>.
    /// </remarks>
    public bool IsForwardProxy { get; init; }

    /// <summary>
    /// Gets the <c>host:port</c> a dial failure to a forward proxy names in place of
    /// <see cref="Host" /> and <see cref="Port" />, or <see langword="null" />, the default, to
    /// name them (BL-6223).
    /// </summary>
    /// <remarks>
    /// <c>tftp://</c> through an HTTP proxy dials the proxy but asks it for a CONNECT-UDP tunnel to the
    /// TFTP server, and curl 8.23.0 writes <c>Failed to connect to &lt;server&gt;:&lt;port&gt; over
    /// proxy &lt;proxy host&gt;</c>, naming the server, and writes the failed dial's
    /// <c>connect to ... failed</c> line with no local end (<c>from  port 0</c>). The connector also
    /// leaves the connection's opening unreported, as curl writes <c>Established connection</c> only
    /// once the tunnel is open and the handler writes it then. Only a target with
    /// <see cref="IsForwardProxy" /> set uses it.
    /// </remarks>
    public string? ConnectFailureDestination { get; init; }

    /// <summary>
    /// Gets who the HTTP request the connection is for acts as at the origin, or <see langword="null" />,
    /// the default, for a transfer that acts as nobody. A connection pool hands out a connection NTLM or
    /// Negotiate authenticated only for the identity it was authenticated for (STD-520, ADR-1677).
    /// </summary>
    public HttpRequestIdentity? RequestIdentity { get; init; }

    /// <summary>
    /// Gets a value indicating whether the request may answer the origin with Negotiate
    /// (<c>--negotiate</c>, <c>--anyauth</c>); <see langword="false" /> by default. A connection pool hands
    /// out a connection Negotiate authenticated for no other request (ADR-1677).
    /// </summary>
    public bool AllowsNegotiate { get; init; }

    /// <summary>
    /// Gets the forward proxy <see cref="Host" /> and <see cref="Port" /> name when
    /// <see cref="IsForwardProxy" /> is set, with the credential each request is sent it, or
    /// <see langword="null" />, the default, when the pool need not tell its users apart.
    /// </summary>
    /// <remarks>
    /// A connection pool keys on it, so a forward proxy connection authenticated as one user
    /// never carries a request for another, as curl 8.22.0 opens a new connection for
    /// <c>--next</c> with different <c>-U</c> (CGR-083). The connector never dials it.
    /// </remarks>
    public ProxyEndpoint? ForwardProxy { get; init; }

    /// <summary>
    /// Gets the <c>Proxy-Authorization</c> an earlier CONNECT of this transfer opened a tunnel with
    /// (<see cref="ConnectResult.ProxyAuthorizationSent" />): the first CONNECT sends it again, a Digest one with its nonce
    /// counted on, without waiting for a <c>407</c>, as curl 8.24.0 does for an FTP data connection (BL-7509);
    /// <see langword="null" />, the default, when there is none.
    /// </summary>
    public string? ProxyAuthorizationKept { get; init; }

    /// <summary>
    /// Gets the <c>Proxy-Authenticate</c> values of the <c>407</c> that refused an earlier transfer's CONNECT
    /// (<see cref="ConnectResult.ProxyRefusingChallenges" />), which the first CONNECT answers from a count of 1 when
    /// there is no <see cref="ProxyAuthorizationKept" />, as curl 8.24.0's OpenSSL build does (BL-7609); empty by default.
    /// </summary>
    public IReadOnlyList<string> ProxyChallengesKept { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether an earlier transfer's CONNECT was refused while the proxy's Digest nonce was held
    /// (<see cref="TransferReport.ProxyDigestStaysAvailable" />): a <c>407</c> to the first CONNECT's kept answer is then
    /// answered by sending it once more, counted on, as curl 8.24.0 does (BL-7609).
    /// </summary>
    public bool ProxyDigestStaysAvailable { get; init; }

    /// <summary>
    /// Gets where the connector reports connection and TLS events, in the order they
    /// happen; <see cref="NoTransferEvents.Instance" />, the default, when nobody is
    /// listening.
    /// </summary>
    /// <remarks>
    /// A handler sets it from <see cref="ITransferContext.Events" />, so no connector
    /// learns about the transfer context (ADR-0046).
    /// </remarks>
    public ITransferEvents Events { get; init; } = NoTransferEvents.Instance;

    /// <summary>
    /// Gets where the connector writes Curl's own diagnostic log for <c>--log-level</c>;
    /// <see cref="NoDiagnosticLog.Instance" />, the default, when the level is
    /// <c>none</c>.
    /// </summary>
    /// <remarks>
    /// A handler sets it from <see cref="ITransferContext.DiagnosticLog" />, so no
    /// connector learns about the transfer context (ADR-0222).
    /// </remarks>
    public IDiagnosticLog DiagnosticLog { get; init; } = NoDiagnosticLog.Instance;

    /// <summary>
    /// Gets the scheme that keys this target in a connection pool, such as <c>http</c> or
    /// <c>https</c>, or <see langword="null" />, the default, when the connection is never
    /// pooled and never served from a pool (ADR-0050).
    /// </summary>
    /// <remarks>
    /// A handler that hands connections back with <see cref="IConnection.MarkReusable" /> sets it;
    /// so does a target that sets <c>https</c> only so its TLS handshake offers
    /// <see cref="ApplicationProtocols" /> and never marks its connection reusable (the gRPC
    /// extension's <c>grpcs://</c> target, ADR-1197). Every other protocol leaves it
    /// <see langword="null" />. Such a target also sets <see cref="IsNeverPooled" />, so it
    /// neither takes an idle <c>https</c> connection to the same origin nor shares one.
    /// </remarks>
    public string? PoolScheme { get; init; }

    /// <summary>
    /// Gets the test a pooled connection's kept protocol session must pass for this transfer to reuse it, or
    /// <see langword="null" /> when any will do. A mail handler refuses a session logged in as another user, so
    /// the pool opens a new connection and writes no <c>Reusing existing</c> line, as curl does (STD-589).
    /// </summary>
    public Func<IConnectionSession, bool>? AcceptsKeptSession { get; init; }

    /// <summary>
    /// Gets a value indicating whether the connection is kept out of the pool in both
    /// directions even though <see cref="PoolScheme" /> is set: it is never served from the
    /// pool, never shared as a multiplexed connection and never put back.
    /// </summary>
    /// <remarks>
    /// The gRPC extension's <c>grpcs://</c> target sets it with <c>PoolScheme = "https"</c>
    /// (ADR-1197), so a pooled <c>https://</c> connection to the same host and port is not
    /// handed to a gRPC call.
    /// </remarks>
    public bool IsNeverPooled { get; init; }

    /// <summary>
    /// Gets a value indicating whether the transfer this connection serves is an HTTP-family one - <c>http</c>, <c>https</c>,
    /// <c>ws</c> or <c>wss</c> - which decides what the connector does with a CONNECT reply header line that holds no colon:
    /// curl 8.23.0 fails such a transfer with exit 43 and skips the line for every other scheme (STD-260).
    /// <see langword="false" />, the default, for any other protocol.
    /// </summary>
    public bool SpeaksHttp { get; init; }

    /// <summary>
    /// Gets how a plain connection's I/O is written as curl's TCP filter lines when the connector
    /// traces that filter, or <see langword="null" />, the default, to leave it to
    /// <see cref="PoolScheme" />: an <c>http</c> connection is written as <c>[TCP]</c> with curl's
    /// 102400-byte receive buffer, any other connection not at all (ADR-0357).
    /// </summary>
    /// <remarks>
    /// The FTP handler sets it for its control and data connections, which curl reads with other
    /// lengths and names <c>[TCP]</c> and <c>[TCP-1]</c> (measured, BL-1259 Notes).
    /// </remarks>
    public TcpIoTraceLines? TcpIoTrace { get; init; }

    /// <summary>
    /// Gets the alternative service to dial in place of <see cref="Host" /> and
    /// <see cref="Port" /> (<c>--alt-svc</c>), or <see langword="null" />, the default, to dial
    /// them.
    /// </summary>
    /// <remarks>
    /// The connector resolves and dials the alternative as it would a <c>--connect-to</c>
    /// destination, and TLS still verifies <see cref="Host" />. A <c>--connect-to</c> mapping
    /// that matches <see cref="Host" /> and <see cref="Port" /> wins over it, as in curl.
    /// </remarks>
    public AltSvcRoute? AltSvcRoute { get; init; }

    /// <summary>
    /// Gets the protocols this connect's TLS handshake offers through ALPN in place of the list the
    /// connector offers HTTP over TLS to the origin, or <see langword="null" />, the default, to offer
    /// that list.
    /// </summary>
    /// <remarks>
    /// The HTTP handler sets it for an <see cref="AltSvcRoute" /> whose alternative switches to another
    /// HTTP version: <c>h2</c> alone to an <c>h2</c> alternative and <c>http/1.1</c> alone to an
    /// <c>h1</c> one, as curl 8.21.0 offers them (measured, BL-948, ADR-0226). A forward proxy's
    /// handshake ignores it.
    /// </remarks>
    public IReadOnlyList<string>? ApplicationProtocols { get; init; }

    /// <summary>
    /// Gets the HTTP version, <c>h2</c> or <c>h1</c>, of the TCP attempt an <c>--http3</c> race starts
    /// before its QUIC one for an <c>--alt-svc</c> entry naming the origin itself, or
    /// <see langword="null" />, the default, when QUIC goes first or nothing races.
    /// </summary>
    /// <remarks>
    /// The HTTP handler sets it on both attempts' target. A connector tracing curl's
    /// <c>[HTTPS-CONNECT]</c> filter writes <c>1st attempt uses &lt;version&gt; from preferred
    /// version</c> and <c>2nd attempt uses h3 from wanted versions</c> for the TCP attempt, and goes on
    /// with that filter for the QUIC one (measured, BL-1320 Notes; BL-1360).
    /// </remarks>
    public string? TcpFirstAttemptVersion { get; init; }

    /// <summary>
    /// Gets where the connector reports how far this target's QUIC connect has come, or <see langword="null" />,
    /// the default, when nobody waits on it. The HTTP handler sets it on both attempts' target when an
    /// <c>--http3</c> race starts with QUIC (ADR-1852).
    /// </summary>
    public QuicConnectProgress? QuicConnectProgress { get; init; }

    /// <summary>
    /// Gets where the connector reports whether this target's TCP connect has seen any data, or <see langword="null" />,
    /// the default, when nobody waits on it. The HTTP handler sets it on both attempts' target when an
    /// <c>--alt-svc</c> entry starts an <c>--http3</c> race with TCP (BL-7297).
    /// </summary>
    public TcpConnectProgress? TcpConnectProgress { get; init; }

    /// <summary>
    /// Gets where the connector reports the phase this target's connect is in, or <see langword="null" />, the default,
    /// when nobody asks. The HTTP handler sets one on every connect it holds to a time limit (ADR-2019).
    /// </summary>
    public ConnectPhaseProgress? PhaseProgress { get; init; }

    /// <summary>
    /// Gets when the <c>--http3</c> race this connect is the second attempt of started, a timestamp of the transfer's
    /// clock, or <see langword="null" />, the default, for any other connect. The connector then counts its
    /// <c>Failed to connect to</c> line from it and writes no DNS cache lines, the first attempt having reported the
    /// name, as curl 8.24.0 does (measured, BL-7300).
    /// </summary>
    public long? RaceStarted { get; init; }

    /// <summary>
    /// Gets the hook asked before each TCP connect attempt how its socket opens, and told when an
    /// attempt's socket closes after a failed connect (libcurl's <c>CURLOPT_OPENSOCKETFUNCTION</c> and
    /// <c>CURLOPT_CLOSESOCKETFUNCTION</c>, ADR-0903), or <see langword="null" />, the default, for the
    /// connector's own sockets.
    /// </summary>
    public ITcpSocketOpener? SocketOpener { get; init; }

    /// <summary>
    /// Gets what opens the connection to <see cref="Proxy" /> in place of a lookup and a dial, given the proxy's host
    /// and port, as an extension that carries every connection through a tunnel does (ADR-2027); <see langword="null" />,
    /// the default, to dial it.
    /// </summary>
    public Func<string, int, CancellationToken, ValueTask<ConnectResult>>? OpenFirstHop { get; init; }

    /// <summary>
    /// Gets the host the TLS handshake sends as its server name (SNI) and checks the server
    /// certificate against in place of <see cref="Host" />, or <see langword="null" />, the
    /// default, to use <see cref="Host" />.
    /// </summary>
    /// <remarks>
    /// The connector still resolves and dials <see cref="Host" />. The LDAP handler sets it for
    /// the second connection curl's WinLDAP opens to an <c>ldaps://</c> server, which names the
    /// machine rather than the URL's host (CGR-289, ADR-0979).
    /// </remarks>
    public string? TlsServerName { get; init; }

    /// <summary>
    /// Gets the host as the URL spelled it (percent-decoded, in the case typed, Unicode names not
    /// converted to their <c>xn--</c> form), which curl's OpenSSL build names in its certificate
    /// host name mismatch message in place of <see cref="Host" />; <see langword="null" />, the
    /// default, to name <see cref="Host" /> (STD-346).
    /// </summary>
    /// <remarks>
    /// The handshake still checks the certificate against <see cref="Host" />; only the message's
    /// wording changes.
    /// </remarks>
    public string? TlsDisplayHost { get; init; }

    /// <summary>
    /// Gets whether the TLS handshake trusts only the system certificate store, ignoring
    /// <c>--cacert</c>, <c>--capath</c>, a CA blob and <c>-k</c>; <see langword="false" />, the
    /// default, to trust as the transfer's options say.
    /// </summary>
    /// <remarks>
    /// A TLS provider that cannot trust otherwise than its options say ignores it. Set for the
    /// same WinLDAP connection as <see cref="TlsServerName" />, which Windows verifies against its
    /// own store whatever curl was told (CGR-289, ADR-0979).
    /// </remarks>
    public bool TrustsSystemStoreOnly { get; init; }

    /// <summary>
    /// Gets whether the TLS handshake checks the server certificate and host name even when the
    /// transfer's <c>-k</c> (<c>--insecure</c>) turns those checks off; <see langword="false" />, the
    /// default, to check as the transfer's options say.
    /// </summary>
    /// <remarks>
    /// <c>-k</c> names trust for the transfer's own server only. The OAuth 2.0 extension sets it for
    /// its token and device authorization endpoints, which it sends the client secret to (EXT-189,
    /// ADR-1596). <c>--cacert</c>, <c>--capath</c> and the pinned public key still apply. A TLS
    /// provider that cannot check otherwise than its options say ignores it.
    /// </remarks>
    public bool IgnoresInsecure { get; init; }

    /// <summary>
    /// Gets whether the transfer fails on an HTTP status of 400 or above (<c>-f</c>, libcurl's
    /// <c>CURLOPT_FAILONERROR</c>; not <c>--fail-with-body</c>); <see langword="false" />, the
    /// default, otherwise.
    /// </summary>
    /// <remarks>
    /// The connector alone acts on it, and a protocol handler passes the failed result on (BL-7588,
    /// ADR-2035): a CONNECT reply with such a status that the connector read whole fails with
    /// <see cref="CurlExitCode.HttpReturnedError" /> and <c>The requested URL returned error: N</c>,
    /// also its <c>-v</c> line, or with <c>HTTP response code said error</c> and no line when the
    /// <c>407</c> drew curl's authentication problem (measured, BL-6049, ADR-1467). A reply that is
    /// broken or cut short keeps its own exit code, whatever its status.
    /// </remarks>
    public bool FailsOnHttpErrorStatus { get; init; }

    /// <summary>Tells <see cref="PhaseProgress" />, when there is one, that this target's connect has entered <paramref name="phase" />.</summary>
    /// <param name="phase">The phase.</param>
    public void ReportPhase(ConnectPhase phase) => PhaseProgress?.ReportEntered(phase);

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

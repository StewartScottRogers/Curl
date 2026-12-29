namespace Curl.Networking;

/// <summary>
/// ADR-0140's routing rule as one pure function: in the OpenSSL build every connection's TLS runs on the
/// hand-built client (ADR-1878); in the Schannel build it does only when an option <c>SslStream</c> cannot
/// honour is in force, and runs on <c>SslStream</c> otherwise.
/// </summary>
/// <remarks>
/// Each row of ADR-0140's table is one condition here. Only the rows whose options reach
/// <see cref="TlsClientOptions" /> are present; the option tasks that carry the others
/// add a condition each; <c>--no-sessionid</c>'s and <c>--ssl-allow-beast</c>'s are ADR-0151's (BL-713):
/// <c>SslStream</c> can neither stop the system's session cache nor the TLS 1.0 CBC split, and so the certificate checks' row is ADR-1690's (BL-7069); <c>--cert-status</c>'s row is ADR-0191's and <c>--curves</c> and
/// <c>--sigalgs</c>' is ADR-0151's (BL-709), and <c>--ssl-sessions</c>' is ADR-0319's (BL-710):
/// <c>SslStream</c> can neither export nor import a session, and <c>--ech</c>'s is ADR-0327's (BL-711): <c>SslStream</c> offers no
/// Encrypted Client Hello, and <c>--tls-earlydata</c>'s is BL-1105's: <c>SslStream</c> sends no 0-RTT early data, and a TLS 1.0 or 1.1 minimum's is ADR-0360's (BL-1143): an operating-system stack may refuse those versions, and <c>SSLKEYLOGFILE</c>'s is BL-2327's: <c>SslStream</c> cannot log its secrets, and the OpenSSL build's traced handshake messages' is ADR-0985's (BL-4010): <c>SslStream</c> shows none of them, and an OpenSSL-build connection with a client certificate's is BL-6880's and BL-6974's: <c>SslStream</c> on Linux sends the certificate before it judges the server's chain, and without the intermediates its file held, and a <c>@SECLEVEL=</c> in <c>--ciphers</c> is BL-7075's: <c>SslStream</c> keeps its own level, and every other OpenSSL-build connection's is BL-7274's (ADR-1878): <c>SslStream</c> on Linux ends a renegotiation that curl completes. QUIC is not routed here: it has no
/// <c>SslStream</c> route at all.
/// </remarks>
public static class TlsClientRouting
{
    // ADR-0140's table, one row per condition, in the order the reason is looked for: the
    // first row that holds names why the hand-built client was chosen (BL-968).
    private static readonly (Func<TlsClientOptions, bool> Holds, string Reason)[] HandBuiltRows =
    [
        (CapsVersionsBelowTls12, "--tls-max caps the versions below TLS 1.2"),
        (options => options.RequireCertificateStatus, "--cert-status asks for the stapled certificate status"),
        (NamesGroupsOrSignatureAlgorithms, "--curves or --sigalgs names the groups or signature algorithms"),
        (options => options.SslSessionsFile is not null, "--ssl-sessions imports and exports sessions"),
        (options => EchModes.Of(options) != EchMode.Off, "--ech offers Encrypted Client Hello"),
        (options => options.NoSessionId, "--no-sessionid turns off the session cache"),
        (options => options.ResumesOnlyFtpControlSession, "a certificate check lets no session but an FTP control connection's be resumed"),
        (AllowsBeastOnTls10, "--ssl-allow-beast with a TLS 1.0 minimum turns off the CBC split"),
        (options => options.AllowEarlyData, "--tls-earlydata sends 0-RTT early data"),
        (LetsVersionsReachBelowTls12, "--tlsv1.0 or --tlsv1.1 lets the versions reach below TLS 1.2"),
        (options => options.KeyLogFile is not null, "SSLKEYLOGFILE logs the TLS secrets"),
    ];

    /// <summary>Chooses the TLS client for a connection made with <paramref name="options" />.</summary>
    /// <param name="options">The connection's TLS options, the origin's or an HTTPS proxy's.</param>
    /// <returns>
    /// <see cref="TlsClientRoute.HandBuilt" /> when a row of ADR-0140's table holds, as one always does off
    /// Windows, otherwise <see cref="TlsClientRoute.SslStream" />.
    /// </returns>
    public static TlsClientRoute Choose(TlsClientOptions options) => ChooseInBuild(options, OperatingSystem.IsWindows());

    /// <summary>Chooses the route for <paramref name="options" /> in the named build, as <see cref="Choose" /> does for the build the platform usually runs.</summary>
    /// <param name="options">The connection's TLS options.</param>
    /// <param name="matchesSchannelBuild">Whether this is the Schannel build.</param>
    /// <returns>The route.</returns>
    internal static TlsClientRoute ChooseInBuild(TlsClientOptions options, bool matchesSchannelBuild) =>
        ReasonInBuild(options, matchesSchannelBuild) is null ? TlsClientRoute.SslStream : TlsClientRoute.HandBuilt;

    /// <summary>
    /// Says why <see cref="Choose" /> chooses the hand-built client for
    /// <paramref name="options" />, naming the option of the first row of ADR-0140's table that
    /// holds, for the diagnostic log's handshake line (BL-968).
    /// </summary>
    /// <param name="options">The connection's TLS options.</param>
    /// <returns>The reason, or <see langword="null" /> when no row holds and <c>SslStream</c> runs the handshake.</returns>
    public static string? Reason(TlsClientOptions options) => ReasonInBuild(options, OperatingSystem.IsWindows());

    /// <summary>
    /// Says why the hand-built client is chosen for <paramref name="options" /> in the named build,
    /// as <see cref="Reason(TlsClientOptions)" /> does for the build the platform usually runs.
    /// </summary>
    /// <param name="options">The connection's TLS options.</param>
    /// <param name="matchesSchannelBuild">Whether this is the Schannel build.</param>
    /// <returns>The reason, or <see langword="null" /> when no row holds and <c>SslStream</c> runs the handshake.</returns>
    internal static string? ReasonInBuild(TlsClientOptions options, bool matchesSchannelBuild)
    {
        ArgumentNullException.ThrowIfNull(options);

        return HandBuiltRows.FirstOrDefault(row => row.Holds(options)).Reason
            ?? (ChecksCaCertificateFileRevocationOnSchannel(options, matchesSchannelBuild) ? StapledRevocationReason : null)
            ?? OpenSslBuildRow(options, matchesSchannelBuild)
            ?? SchannelClientCertificateRow(options, matchesSchannelBuild)
            ?? SchannelAlgorithmListRow(options, matchesSchannelBuild);
    }

    private static string? OpenSslBuildRow(TlsClientOptions options, bool matchesSchannelBuild) =>
        TracesHandshakeMessagesInOpenSslBuild(options, matchesSchannelBuild) ? HandshakeMessageTraceReason
        : SendsClientCertificateInOpenSslBuild(options, matchesSchannelBuild) ? ClientCertificateReason
        : SetsSecurityLevelInOpenSslBuild(options, matchesSchannelBuild) ? SecurityLevelReason
        : matchesSchannelBuild ? null
        : OpenSslBehaviourReason;

    // The row of every other OpenSSL-build connection (BL-7274, ADR-1878). SslStream on Linux answers a HelloRequest with
    // SSL_do_handshake, which refuses the application data a server sends before it reads the new ClientHello (exit 56),
    // where curl's SSL_read takes it in. The request is sent by then, so the client has to be chosen before the handshake.
    private const string OpenSslBehaviourReason =
        "the OpenSSL build renegotiates and resumes sessions as OpenSSL does, which SslStream does not";

    private const string ClientCertificateReason =
        "the OpenSSL build verifies the server before it sends the client certificate, and sends the certificate's whole chain, which SslStream does not";

    // The client-certificate row (STD-471, BL-6880): curl 8.24.0's OpenSSL build verifies the server's chain inside the
    // handshake and refuses a chain that fails with an alert, before it sends a client certificate. SslStream on Linux
    // judges the chain only once the handshake is over, having sent the certificate to a server it then refuses, so a
    // connection that carries a client certificate runs on the hand-built client, which refuses the chain first. Under -k
    // too: SslStream sends the client's own certificate without the others its file held (STD-518, BL-6974, ADR-1676).
    private static bool SendsClientCertificateInOpenSslBuild(TlsClientOptions options, bool matchesSchannelBuild) =>
        !matchesSchannelBuild && (options.ClientCertificate is not null || options.ClientCertificateBlob is not null);

    private const string SecurityLevelReason = "--ciphers sets a security level, which SslStream does not hold the handshake to";

    // The security-level row (BL-7075, ADR-1783): @SECLEVEL= decides which suites, groups and signature schemes are offered
    // and how small a DHE prime is accepted, where SslStream keeps the operating system's level.
    private static bool SetsSecurityLevelInOpenSslBuild(TlsClientOptions options, bool matchesSchannelBuild) =>
        !matchesSchannelBuild && OpenSslSecurityLevel.Of(options) != OpenSslSecurityLevel.Default;

    // ADR-2034 (BL-7586): Schannel signs for a client certificate only with a key Windows keeps in a file or a store, so one from a
    // file or from memory is presented by the hand-built client, whose key is in memory alone, as curl's is.
    private static string? SchannelClientCertificateRow(TlsClientOptions options, bool matchesSchannelBuild) =>
        matchesSchannelBuild && ClientCertificateLoader.LoadsKeyFromFileOrMemory(options, matchesSchannelBuild) ? SchannelClientCertificateReason : null;

    private const string SchannelClientCertificateReason =
        "the client certificate's private key is kept in memory alone, and SslStream signs on Windows only with a key Windows stores";

    private static string? SchannelAlgorithmListRow(TlsClientOptions options, bool matchesSchannelBuild) =>
        matchesSchannelBuild && options.Ciphers is not null ? SchannelAlgorithmListReason : null;

    // ADR-1245 (BL-4964): the Schannel build offers only the suites a --ciphers ALG_ID list allows,
    // which SslStream cannot restrict on Windows.
    private const string SchannelAlgorithmListReason = "the Schannel build offers only the cipher suites the --ciphers algorithm list allows";

    private const string StapledRevocationReason = "the Schannel build checks the --cacert chain's revocation, which a stapled OCSP response answers";

    private const string HandshakeMessageTraceReason = "the OpenSSL build traces the handshake messages, which SslStream does not show";

    // The handshake-message-trace row (ADR-0985, BL-4010, CGR-226): curl's OpenSSL build writes
    // one -v line per handshake message, which SslStream never shows, so a connection whose
    // messages are traced runs on the hand-built client, which reports them (ADR-0983).
    private static bool TracesHandshakeMessagesInOpenSslBuild(TlsClientOptions options, bool matchesSchannelBuild) =>
        !matchesSchannelBuild && options.TracesHandshakeMessages;

    // The stapled-revocation row (ADR-0834, CGR-014): curl's Schannel build checks a --cacert
    // chain's revocation against the OCSP response the server stapled, which SslStream never
    // hands over, so that check runs on the hand-built client, whose hello asks for the staple.
    private static bool ChecksCaCertificateFileRevocationOnSchannel(TlsClientOptions options, bool matchesSchannelBuild) =>
        matchesSchannelBuild && options.HasCaCertificates && !options.SkipRevocationCheck && !options.Insecure;

    // The --ssl-allow-beast row (ADR-0151, BL-713): SslStream cannot turn off the TLS 1.0 CBC
    // split, so a range that reaches TLS 1.0 runs on the hand-built client. A TLS 1.0 or 1.1
    // ceiling is hand-built already; this adds a TLS 1.0 minimum under a higher one.
    private static bool AllowsBeastOnTls10(TlsClientOptions options) =>
        options.AllowBeast && options.MinimumVersion is TlsVersion.Tls10;

    // The --curves and --sigalgs row (ADR-0151, BL-709): SslStream offers the groups and
    // signature schemes the operating system chooses.
    private static bool NamesGroupsOrSignatureAlgorithms(TlsClientOptions options) =>
        options.Curves is not null || options.SignatureAlgorithms is not null;

    // The legacy-minimum row (ADR-0360, BL-1143): --tlsv1.0 or --tlsv1.1 with no legacy ceiling,
    // which the hand-built client offers from TLS 1.3 down, so a TLS 1.0 or 1.1 server connects even
    // where the operating system's stack refuses those versions, as curl with Schannel does.
    private static bool LetsVersionsReachBelowTls12(TlsClientOptions options) =>
        options.MinimumVersion is TlsVersion.Tls10 or TlsVersion.Tls11;

    // The legacy-versions row: --tls-max 1.0 or 1.1, which the operating system's stack
    // refuses (ADR-0138 measured exit 35).
    private static bool CapsVersionsBelowTls12(TlsClientOptions options) =>
        options.MaximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11;
}

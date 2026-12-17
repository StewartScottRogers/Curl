namespace Curl.Cli;

/// <summary>
/// The four lines <c>-V</c> / <c>--version</c> prints, as ADR-0021 decides: curl 8.22.0's version,
/// release date and format, the TLS backend <c>SslStream</c> sits on as the one library named, and
/// <c>Protocols:</c> and <c>Features:</c> listing only what Curl serves. The lines carry no line
/// terminator; the console layer chooses the newline (CRLF on Windows, as the mingw reference writes).
/// </summary>
/// <remarks>
/// Keep <see cref="ProtocolsLine"/> and <see cref="FeaturesLine"/> current (ADR-0021, Decision 6): the task
/// that registers a handler in <c>CurlComposition.CreateProtocolHandlers</c>, or lands a feature curl
/// lists, adds it here and to <c>CurlVersionTextTests</c> in the same change.
/// </remarks>
public static class CurlVersionText
{
    /// <summary>The second line, the reference build's release date.</summary>
    public const string ReleaseDateLine = "Release-Date: 2026-12-09";

    /// <summary>
    /// The third line: the schemes the registered handlers serve, in curl's alphabetical order —
    /// <c>file</c>, <c>dict</c>, <c>ftp</c>/<c>ftps</c>, <c>gopher</c>/<c>gophers</c>, <c>telnet</c>, <c>tftp</c>,
    /// <c>imap</c>/<c>imaps</c>, <c>mqtt</c>/<c>mqtts</c>, <c>pop3</c>/<c>pop3s</c>, <c>rtsp</c>, <c>scp</c>/<c>sftp</c>, <c>smtp</c>/<c>smtps</c>, <c>ws</c>/<c>wss</c> and <c>http</c>/<c>https</c> —
    /// and <c>ipfs</c>/<c>ipns</c>, which the tool serves by rewriting to a gateway as curl does and which
    /// every curl 8.21.0 build lists (ADR-0021 amendment, BL-1417). The same line on every platform.
    /// curl 8.23.0 dropped SMB, so <c>smb</c> and <c>smbs</c> are not listed (BL-6189, ADR-1528).
    /// </summary>
    public const string ProtocolsLine = "Protocols: dict file ftp ftps gopher gophers http https imap imaps ipfs ipns ldap ldaps mqtt mqtts pop3 pop3s rtsp scp sftp smtp smtps telnet tftp ws wss";

    /// <summary>
    /// The fourth line: the curl features the code gives evidence for, in curl's order (alphabetical,
    /// ignoring case): the line for Linux and macOS, the OpenSSL reference build. <see cref="WindowsFeaturesLine"/>
    /// is the Windows line, which drops <c>GSS-API</c> and <c>SSLS-EXPORT</c>
    /// and adds <c>SSPI</c>. ADR-0021's four, plus <c>brotli</c> and <c>libz</c> now that the registered
    /// HTTP handler decodes <c>br</c>, <c>gzip</c> and <c>deflate</c> bodies, and <c>HTTP2</c>
    /// now that curl offers h2 by ALPN by default (ADR-1274), and <c>GSS-API</c> off Windows, and
    /// <c>Kerberos</c> and <c>SPNEGO</c> on every platform, now that <c>--negotiate</c> is answered
    /// (ADR-0142, ADR-0176). No <c>NTLM</c>: curl 8.24.0 dropped it and lists it no more, whatever Curl's extensions add (ADR-1641, BL-6742).
    /// <c>HTTP3</c> on every platform, as curl 8.21.0 built with ngtcp2 and nghttp3 lists it, because Curl speaks HTTP/3 over its hand-built QUIC and accepts <c>--http3</c> and <c>--http3-only</c> (ADR-1282, superseding ADR-0540, ADR-0521 and ADR-0451, BL-5289).
    /// No <c>TLS-SRP</c>: curl 8.22.0 dropped TLS-SRP, so its <c>lib/version.c</c> lists it no more (ADR-0480, BL-2152).
    /// BL-1417's audit added <c>alt-svc</c>, <c>HSTS</c>, <c>HTTPS-proxy</c>, <c>IDN</c>,
    /// <c>PSL</c>, <c>UnixSockets</c> and <c>zstd</c>, each with evidence in the code (ADR-0021 amendment). No <c>HTTPSRR</c>: neither reference build lists it, though Curl's HTTPS records still work when asked for (ADR-0856, ADR-0957).
    /// No <c>ECH</c>: no reference build lists it, since curl builds ECH only on request, and <c>--ech</c> is refused as every reference build refuses it (ADR-0448, ADR-0520, ADR-0918).
    /// <c>threadsafe</c> on every platform, after <c>SSL</c> (and <c>SSPI</c>) as both reference builds list it,
    /// because Curl's process-wide set-up is thread-safe (ADR-0444, BL-1828).
    /// <c>SSLS-EXPORT</c> off Windows, after <c>SSL</c>, as the OpenSSL reference build lists it, because
    /// <c>--ssl-sessions</c> loads and saves TLS session tickets there (ADR-0319, ADR-0519, BL-2331); the
    /// Schannel build refuses <c>--ssl-sessions</c> (ADR-0397), so <see cref="WindowsFeaturesLine"/> leaves it out.
    /// </summary>
    public const string FeaturesLine = "Features: alt-svc AsynchDNS brotli GSS-API HSTS HTTP2 HTTP3 HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSLS-EXPORT threadsafe UnixSockets zstd";

    /// <summary>
    /// The fourth line on Windows: <see cref="FeaturesLine"/> with <c>SSPI</c> after <c>SSL</c>, as the
    /// Schannel reference build lists it, because NTLM, Negotiate and Kerberos answer through SSPI on
    /// Windows (ADR-0142) and the features must say so (ADR-0439, BL-1796), and without <c>ECH</c>, which
    /// the Schannel reference build does not list, refusing <c>--ech</c> as it does (ADR-0448, ADR-0918), and
    /// without <c>GSS-API</c>, which the Schannel reference build does not list because Negotiate and
    /// Kerberos answer through SSPI there (ADR-0449, BL-1823), with <c>HTTP2</c>, as the port speaks HTTP/2 by ALPN by default (ADR-1274), with <c>HTTP3</c> (ADR-1282), and with <c>Unicode</c> after <c>threadsafe</c>, as Windows' own curl 8.23.0 lists it, because the port reads its arguments and names its files in Unicode there (ADR-1542).
    /// </summary>
    public const string WindowsFeaturesLine = "Features: alt-svc AsynchDNS brotli HSTS HTTP2 HTTP3 HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSPI threadsafe Unicode UnixSockets zstd";

    /// <summary>Returns the four lines for the platform described, without line terminators.</summary>
    /// <param name="isWindows">Whether the running system is Windows (<see cref="OperatingSystem.IsWindows"/>).</param>
    /// <param name="isMacOS">Whether the running system is macOS (<see cref="OperatingSystem.IsMacOS"/>); read only when <paramref name="isWindows"/> is <see langword="false"/>.</param>
    /// <returns>
    /// The version line, <see cref="ReleaseDateLine"/>, <see cref="ProtocolsLine"/>, and
    /// <see cref="WindowsFeaturesLine"/> on Windows or <see cref="FeaturesLine"/> anywhere else.
    /// The version line names the mingw triple, <c>Schannel</c> and the 8.24.0 Schannel build's library versions on Windows (ADR-1645), the Apple triple and
    /// <c>SecureTransport</c> on macOS, and the GNU/Linux triple and <c>OpenSSL</c> anywhere else.
    /// </returns>
    public static IReadOnlyList<string> Lines(bool isWindows, bool isMacOS) =>
        isWindows
            ? [VersionLine(isWindows, isMacOS), ReleaseDateLine, ProtocolsLine, WindowsFeaturesLine]
            : [VersionLine(isWindows, isMacOS), ReleaseDateLine, ProtocolsLine, FeaturesLine];

    private static string VersionLine(bool isWindows, bool isMacOS) =>
        isWindows ? "curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 Schannel zlib/1.4 brotli/1.2.1 zstd/1.6.0 WinIDN libpsl/0.23.3 libssh2/1.11.1 WinLDAP"
        : isMacOS ? "curl 8.24.0 (aarch64-apple-darwin25.0.0) libcurl/8.24.0 SecureTransport"
        : "curl 8.24.0 (x86_64-pc-linux-gnu) libcurl/8.24.0 OpenSSL";
}

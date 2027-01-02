using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The production <see cref="ITlsProvider" />: runs the client handshake with .NET's
/// <see cref="SslStream" /> over the plaintext connection, verifying the server
/// certificate and host name as curl does unless <see cref="TlsClientOptions.Insecure" />
/// is set. With <see cref="TlsClientOptions.CaCertificateFile" /> the chain must lead to a
/// certificate in that PEM file instead of the system store. It and
/// <see cref="KerberosKdcProxyTlsClient" />, whose trust is a KDC proxy's own (ADR-0300), are the
/// only types in the solution that construct an <see cref="SslStream" />.
/// </summary>
/// <remarks>
/// Per ADR-0009 it behaves like the curl build the platform usually runs: the Schannel
/// build on Windows and the OpenSSL build elsewhere. The two differ in their failure
/// messages, in what makes a <c>--cacert</c> file exit 77, and in
/// <see cref="TlsClientOptions.CaCertificateDirectory" />, which the OpenSSL build honours
/// and the Schannel build ignores with <see cref="Warnings" />.
/// </remarks>
public sealed class SslStreamTlsProvider : IHandshakeReportingTlsProvider, ITlsProviderWithWarnings, ISystemStoreTrustTlsProvider, IInsecureIgnoringTlsProvider, ITlsProviderWithHandBuiltRedial
{
    /// <inheritdoc />
    TlsClientRoute IHandshakeReportingTlsProvider.Route => TlsClientRoute.SslStream;

    /// <inheritdoc />
    string? IHandshakeReportingTlsProvider.RouteReason => null;

    // The one warning curl 8.21.0's Schannel build writes for --capath (ADR-0009), unwrapped:
    // the console wraps it at the terminal width, into two lines at curl's default 79 columns.
    private static readonly string[] SchannelCaCertificateDirectoryWarnings =
    [
        "Warning: ignoring setting the CA path for the proxy, not supported by libcurl with Schannel",
    ];

    // Held in a field so the delegate is made once, not cached behind a branch in every constructor.
    private static readonly Func<SslStream, SslClientAuthenticationOptions, CancellationToken, Task> SslStreamAuthenticateAsClientAsync =
        static (sslStream, authenticationOptions, cancellationToken) =>
            sslStream.AuthenticateAsClientAsync(authenticationOptions, cancellationToken);

    /// <summary>
    /// The CA bundle the OpenSSL build's <c>SSL Trust Anchors:</c> lines name when <c>--cacert</c> is not
    /// given: <see cref="NamedCaBundle" /> of <see cref="ServerCertificateVerification.ConfigureCaBundleCandidates" />
    /// on this computer, as curl 8.24.0 names <c>/etc/ssl/certs/ca-certificates.crt</c> on Debian (measured, BL-7296).
    /// </summary>
    internal static string OpenSslDefaultCaCertificateFile { get; } =
        NamedCaBundle(ServerCertificateVerification.ConfigureCaBundleCandidates, PathAsGivenFiles.ForProcess.FileExists);

    /// <summary>The bundle the <c>CAfile:</c> line names: the first of <paramref name="candidates" /> that exists, or the first of all when none does.</summary>
    /// <param name="candidates">The paths a curl build looks for, in its order; at least one.</param>
    /// <param name="exists">Whether a path names a file.</param>
    /// <returns>The path named.</returns>
    internal static string NamedCaBundle(IReadOnlyList<string> candidates, Func<string, bool> exists) =>
        candidates.FirstOrDefault(exists) ?? candidates[0];

    /// <summary>The <c>CApath</c> the OpenSSL build names without <c>--capath</c>, even beside <c>--cacert</c> (measured with curl 8.24.0, ADR-1796).</summary>
    internal const string OpenSslDefaultCaCertificateDirectory = "/etc/ssl/certs";

    private readonly TlsClientOptions _options;

    private readonly bool _matchesSchannelBuild;

    // The peers this provider has begun a handshake with: the Schannel build keeps one credential
    // handle per peer and says so on the next handshake to it (CGR-290).
    private readonly SchannelCredentialHandlePeers _credentialHandlePeers = new();

    private readonly SslProtocols _offeredProtocols;

    // The highest version offered: the options' ceiling, or TLS 1.2 for the Schannel build
    // with --ciphers (ADR-0896), whose failure text names it.
    private readonly TlsVersion _offeredMaximumVersion;

    private readonly TimeProvider _timeProvider;

    private readonly IClientCertificateStore _certificateStore;

    // SslStream follows Windows' settings by itself; the hand-built client is told them (ADR-2042).
    private readonly WindowsTlsPolicy? _windowsPolicy;

    private readonly ServerCertificateVerification _verification;

    /// <summary>
    /// Creates the provider for the curl build this platform usually runs: Schannel on
    /// Windows, OpenSSL elsewhere, timing its handshakes on <see cref="TimeProvider.System" />.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    public SslStreamTlsProvider(TlsClientOptions options)
        : this(options, TimeProvider.System)
    {
    }

    /// <summary>
    /// Creates the provider for the curl build this platform usually runs: Schannel on
    /// Windows, OpenSSL elsewhere.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="timeProvider">
    /// Takes the timestamps in a successful handshake's <see cref="ConnectResult.Timings" />;
    /// pass the connector's, so a reader can subtract one connector timestamp from another.
    /// </param>
    public SslStreamTlsProvider(TlsClientOptions options, TimeProvider timeProvider)
        : this(OpenSslSystemPolicy.AppliedTo(options, OperatingSystem.IsWindows()), OperatingSystem.IsWindows(), timeProvider, new SystemClientCertificateStore(), WindowsTlsPolicy.ForBuild(OperatingSystem.IsWindows()))
    {
    }

    /// <summary>
    /// Creates the provider for a named curl build, so either build's behaviour can be
    /// tested on any platform, timing its handshakes on <see cref="TimeProvider.System" />.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="matchesSchannelBuild">
    /// <see langword="true" /> to behave like curl's Schannel build, <see langword="false" />
    /// like its OpenSSL build.
    /// </param>
    internal SslStreamTlsProvider(TlsClientOptions options, bool matchesSchannelBuild)
        : this(options, matchesSchannelBuild, TimeProvider.System)
    {
    }

    /// <summary>
    /// Creates the provider for a named curl build with the clock its handshakes are timed on.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="matchesSchannelBuild">
    /// <see langword="true" /> to behave like curl's Schannel build, <see langword="false" />
    /// like its OpenSSL build.
    /// </param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    internal SslStreamTlsProvider(TlsClientOptions options, bool matchesSchannelBuild, TimeProvider timeProvider)
        : this(options, matchesSchannelBuild, timeProvider, new SystemClientCertificateStore())
    {
    }

    /// <summary>
    /// Creates the provider for a named curl build with the clock its handshakes are timed on
    /// and the certificate stores a Schannel <c>--cert</c> store path is looked up in.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="matchesSchannelBuild">
    /// <see langword="true" /> to behave like curl's Schannel build, <see langword="false" />
    /// like its OpenSSL build.
    /// </param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    /// <param name="certificateStore">Opens the store a Schannel <c>--cert</c> store path names.</param>
    /// <param name="windowsPolicy">What Windows allows the hand-built client this provider hands a handshake to; everything when it is <see langword="null" />.</param>
    /// <exception cref="ArgumentException">
    /// <see cref="TlsClientOptions.MinimumVersion" /> is above <see cref="TlsClientOptions.MaximumVersion" />.
    /// </exception>
    internal SslStreamTlsProvider(
        TlsClientOptions options,
        bool matchesSchannelBuild,
        TimeProvider timeProvider,
        IClientCertificateStore certificateStore,
        WindowsTlsPolicy? windowsPolicy = null)
    {
        _windowsPolicy = windowsPolicy;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        var offeredRange = SchannelAlgorithmList.WithLegacyCredentialRange(options, matchesSchannelBuild);
        _offeredProtocols = TlsVersionRange.ToSslProtocols(offeredRange.MinimumVersion, offeredRange.MaximumVersion);
        _offeredMaximumVersion = offeredRange.MaximumVersion;
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _certificateStore = certificateStore ?? throw new ArgumentNullException(nameof(certificateStore));
        _matchesSchannelBuild = matchesSchannelBuild;
        _verification = new ServerCertificateVerification(options, matchesSchannelBuild, timeProvider);
        Warnings = WarningsFor(options, matchesSchannelBuild);
        _handBuiltProvider = new(() => new HandBuiltTlsProvider(options, matchesSchannelBuild, timeProvider, certificateStore, SystemTlsRandomSource.Instance, windowsPolicy: windowsPolicy));
    }

    // The hand-built client the OpenSSL build runs a session-resuming handshake on: SslStream
    // offers no way to resume one connection's session on a connection to another port. Both builds present a client
    // certificate from a file or from memory on it (ADR-2034).
    private readonly Lazy<HandBuiltTlsProvider> _handBuiltProvider;

    /// <summary>
    /// Performs a handshake that resumes, or leaves a session for a later handshake to resume,
    /// across connections, as FTP's control and data connections do. The Schannel build runs
    /// the overload with events, Windows resuming the session itself; the OpenSSL build runs it
    /// on a <see cref="HandBuiltTlsProvider" /> of this provider's options (ADR-1468).
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="sessionSource">The connection whose session to resume, <paramref name="plaintext" /> itself for the first one.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the overload with events returns.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientResumingSessionOfAsync(
        IConnection plaintext,
        IConnection sessionSource,
        string targetHost,
        ITransferEvents events,
        CancellationToken cancellationToken) =>
        _matchesSchannelBuild
            ? AuthenticateWithAsync(_verification, plaintext, targetHost, events, isProxy: false, [], SessionPeerOf(sessionSource), cancellationToken)
            : _handBuiltProvider.Value.AuthenticateAsClientResumingSessionOfAsync(plaintext, sessionSource, targetHost, events, cancellationToken);

    // An FTP control connection opened without a known peer still lends its data connection its session: that peer is the one
    // connection, by both ends' addresses.
    internal static TlsSessionPeer? SessionPeerOf(IConnection sessionSource) =>
        sessionSource.TlsSessionPeer
        ?? (sessionSource.LocalEndPoint is { } local ? new TlsSessionPeer("connection", $"{sessionSource.RemoteEndPoint} {local}", 0) : null);

    /// <summary>
    /// Returns the lines the build writes to standard error for options it ignores, as
    /// <see cref="Warnings" /> holds them: the Schannel build's one <c>--capath</c> warning,
    /// unwrapped, when <see cref="TlsClientOptions.CaCertificateDirectory" /> is set, otherwise
    /// none. <see cref="HandBuiltTlsProvider" /> reports the same.
    /// </summary>
    /// <param name="options">The settings the handshakes run with.</param>
    /// <param name="matchesSchannelBuild">Whether the provider behaves like curl's Schannel build.</param>
    /// <returns>The warning lines, each without its line ending.</returns>
    internal static IReadOnlyList<string> WarningsFor(TlsClientOptions options, bool matchesSchannelBuild) =>
        matchesSchannelBuild && options.CaCertificateDirectory is not null
            ? SchannelCaCertificateDirectoryWarnings
            : [];

    /// <summary>
    /// Gets the lines curl writes to standard error, unless <c>-s</c> is given, for options
    /// this build ignores: the Schannel build's one <c>--capath</c> warning, unwrapped, when
    /// <see cref="TlsClientOptions.CaCertificateDirectory" /> is set, otherwise none. Each
    /// line is without its line ending.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>
    /// Gets the record of which verification settings own each host's resumable sessions
    /// (<see cref="SslStreamSessionPartitions" />, CGR-164). Defaults to the process's
    /// <see cref="SslStreamSessionPartitions.Process" />; tests give each provider its own.
    /// </summary>
    internal SslStreamSessionPartitions SessionPartitions { get; init; } = SslStreamSessionPartitions.Process;

    /// <summary>
    /// Gets the factory that builds the OpenSSL build's <see cref="CipherSuitesPolicy" /> from
    /// the suites <c>--ciphers</c> and <c>--tls13-ciphers</c> select, returning
    /// <see langword="null" /> where the platform cannot apply them. Defaults to
    /// <see cref="Networking.CipherSuitesPolicyFactory.ForThisPlatform" />; tests replace it.
    /// </summary>
    internal ICipherSuitesPolicyFactory CipherSuitesPolicyFactory { get; init; } =
        Networking.CipherSuitesPolicyFactory.ForThisPlatform;

    /// <summary>
    /// Gets whether the OpenSSL build offers OpenSSL's default suites when neither <c>--ciphers</c> nor
    /// <c>--tls13-ciphers</c> is given, as curl does, instead of the platform's own list. Defaults to
    /// <see langword="true" /> on Linux, where .NET's list lacks suites many TLS 1.2 servers are limited to
    /// (ADR-1802); tests set it.
    /// </summary>
    internal bool OffersOpenSslDefaultSuites { get; init; } = OperatingSystem.IsLinux();

    /// <summary>
    /// Gets the step that runs the client handshake on the <see cref="SslStream" /> with the
    /// options the provider built. Defaults to
    /// <see cref="SslStream.AuthenticateAsClientAsync(SslClientAuthenticationOptions, CancellationToken)" />;
    /// tests replace it to see the options.
    /// </summary>
    internal Func<SslStream, SslClientAuthenticationOptions, CancellationToken, Task> AuthenticateSslStreamAsClientAsync { get; init; } =
        SslStreamAuthenticateAsClientAsync;

    /// <summary>
    /// Gets the settings the provider was built with.
    /// </summary>
    internal TlsClientOptions Options => _options;

    /// <summary>Gets what Windows allows the hand-built client this provider hands a handshake to.</summary>
    internal WindowsTlsPolicy? WindowsPolicy => _windowsPolicy;

    /// <summary>
    /// Gets the provider that runs a redialled handshake in place of the
    /// <see cref="HandBuiltTlsProvider" /> built from the same settings (ADR-1459), or
    /// <see langword="null" />, the default, for that one; tests replace it.
    /// </summary>
    internal ITlsProvider? HandBuiltRedialProvider { get; init; }

    // The hosts whose handshakes ask TcpConnector for the hand-built client from now on, shared
    // with every copy WithSystemStoreOnlyTrust and WithInsecureIgnored make.
    private ConcurrentDictionary<string, bool> HostsRunByHand { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    // The failed results that asked for a redial; an entry lives no longer than its result.
    private readonly ConditionalWeakTable<ConnectResult, string> _redialRequests = [];

    /// <inheritdoc />
    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        _verification.VerifyChain(certificates, targetHost);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites) =>
        _handBuiltProvider.Value.TermsOfOwnTls12Handshake(runnableCipherSuites);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnQuicHandshake() => QuicTlsOptions.TermsOfOwnHandshake(_options, _matchesSchannelBuild, _verification.RefusalOfStapledStatus, _verification);

    /// <inheritdoc />
    public ITlsProvider TrustedFor(ConnectTarget target) => TcpConnector.TrustedAs(target, this);

    /// <inheritdoc />
    public ITlsProvider WithSystemStoreOnlyTrust() => WithOptions(ISystemStoreTrustTlsProvider.SystemStoreOnly(_options));

    /// <inheritdoc />
    public ITlsProvider WithInsecureIgnored() => WithOptions(IInsecureIgnoringTlsProvider.InsecureIgnored(_options));

    // A copy of this provider with other settings, sharing everything else it holds.
    private SslStreamTlsProvider WithOptions(TlsClientOptions options) =>
        new(options, _matchesSchannelBuild, _timeProvider, _certificateStore, _windowsPolicy)
        {
            SessionPartitions = SessionPartitions,
            CipherSuitesPolicyFactory = CipherSuitesPolicyFactory,
            OffersOpenSslDefaultSuites = OffersOpenSslDefaultSuites,
            AuthenticateSslStreamAsClientAsync = AuthenticateSslStreamAsClientAsync,
            HandBuiltRedialProvider = HandBuiltRedialProvider,
            HostsRunByHand = HostsRunByHand,
        };

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The target host is passed to the handshake for server name indication and is the
    /// name the certificate is checked against. A certificate that fails the check is
    /// exit 60 (<see cref="CurlExitCode.PeerFailedVerification" />), except that the
    /// Schannel build reports a certificate that is only out of date, checked against the
    /// system store, as exit 35 with Schannel's <c>SEC_E_CERT_EXPIRED</c>. With
    /// <see cref="TlsClientOptions.CaCertificateFile" /> the Schannel build also checks
    /// revocation, unless <see cref="TlsClientOptions.SkipRevocationCheck" /> is set, and an
    /// unknown revocation status is exit 60 (ADR-0321). Any other failure,
    /// such as no TLS version both sides allow or the server closing mid-handshake, is
    /// exit 35 (<see cref="CurlExitCode.SslConnectError" />). The handshake offers the
    /// versions from <see cref="TlsClientOptions.MinimumVersion" /> up to
    /// <see cref="TlsClientOptions.MaximumVersion" /> (<see cref="TlsVersionRange" />). Where
    /// the operating system will not offer a range below TLS 1.2 at all, the Schannel build
    /// reports what curl's Schannel build reports when the server refuses it,
    /// <c>failed to receive handshake</c> (measured, BL-502); connecting to a server that
    /// speaks only TLS 1.0 or 1.1 where the operating system refuses them is BL-714's
    /// hand-built TLS client. A
    /// <see cref="TlsClientOptions.CaCertificateFile" /> that cannot be read is exit 77
    /// (<see cref="CurlExitCode.SslCacertBadfile" />). In the OpenSSL build so is one that
    /// holds no certificate or a certificate block that does not parse; in the Schannel
    /// build such a file trusts only the certificates that do parse, so verification fails
    /// with exit 60 when there are none. In the OpenSSL build every certificate in the
    /// <see cref="TlsClientOptions.CaCertificateDirectory" /> is trusted beside the
    /// <c>--cacert</c> file or the system store; a missing directory, or a file in it that
    /// cannot be read, adds nothing. No file is read when
    /// <see cref="TlsClientOptions.Insecure" /> is set. A <see cref="TlsClientOptions.Ciphers" />
    /// or <see cref="TlsClientOptions.Tls13Ciphers" /> value the build cannot apply is exit 59
    /// (<see cref="CurlExitCode.SslCipher" />), as ADR-0011 decides. The plaintext connection is
    /// disposed on every failure and on cancellation.
    /// </para>
    /// <para>
    /// A success carries <see cref="ConnectResult.Timings" /> from the provider's
    /// <see cref="TimeProvider" />: <see cref="ConnectTimings.TlsHandshakeCompleted" /> when the
    /// handshake completed, and <see cref="ConnectTimings.Started" /> and
    /// <see cref="ConnectTimings.Connected" /> both when it began, the moment the plaintext
    /// connection was handed over; <see cref="ConnectTimings.NameResolved" /> is
    /// <see langword="null" />, since the provider resolves nothing. <see cref="TcpConnector" />
    /// keeps only the handshake's completion and supplies the rest itself.
    /// </para>
    /// <para>
    /// A success also carries <see cref="ConnectResult.PeerCertificates" />: the server's
    /// certificate and then the others it sent, in the order sent, as curl's Schannel build
    /// lists them for <c>%{certs}</c> (ADR-0054). They are taken in the validation callback,
    /// whether or not the certificate is verified, since <see cref="SslStream" /> hands the
    /// rest of what the server sent to that callback alone. The OpenSSL build's failure carries them
    /// too when it refuses the certificate after the handshake (ADR-1713).
    /// </para>
    /// </remarks>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, NoTransferEvents.Instance, cancellationToken);

    /// <summary>
    /// Performs the client handshake as
    /// <see cref="AuthenticateAsClientAsync(IConnection, string, CancellationToken)" /> does
    /// and, when it succeeds, reports a <see cref="TlsHandshakeEvent" /> to
    /// <paramref name="events" /> (BL-404).
    /// </summary>
    /// <remarks>
    /// The event carries the negotiated version and cipher suite, the server's certificate,
    /// whether its chain verified, <see cref="TlsHandshakeEvent.CertificateVerifyResult" /> as
    /// <see cref="OpenSslVerifyResult" /> maps it, and
    /// <see cref="TlsHandshakeEvent.PeerCertificateChain" />: the verified chain when the chain
    /// verified, else what the server sent. This overload offers no ALPN, and
    /// <see cref="SslStream" /> exposes neither the key-exchange group nor the peer's signature
    /// type, so those stay <see langword="null" /> (ADR-0085).
    /// </remarks>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the completed handshake is reported.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the three-argument overload describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy: false, cancellationToken);

    /// <summary>
    /// Performs the client handshake as
    /// <see cref="AuthenticateAsClientAsync(IConnection, string, CancellationToken)" /> does,
    /// reporting to <paramref name="events" /> a <see cref="TlsTrustEvent" /> before the
    /// handshake and, when it succeeds, a <see cref="TlsHandshakeEvent" /> (BL-404, BL-452).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The trust is reported once the cipher suites and any client certificate are ready and
    /// before a <see cref="TlsClientOptions.CaCertificateFile" /> is read, as curl's OpenSSL
    /// build writes its <c>SSL Trust</c> lines before it loads the file:
    /// <see cref="TlsTrustEvent.VerifiesPeer" /> unless <see cref="TlsClientOptions.Insecure" />,
    /// the <c>--cacert</c> file or else <see cref="OpenSslDefaultCaCertificateFile" />, and the
    /// <c>--capath</c> directory. The default file is only named: verification without
    /// <c>--cacert</c> still uses the system store.
    /// </para>
    /// <para>
    /// The handshake event is as the four-argument overload describes, with
    /// <see cref="TlsHandshakeEvent.IsProxy" /> from <paramref name="isProxy" /> and
    /// <see cref="TlsHandshakeEvent.VerifiedHostName" /> the target host without IPv6
    /// brackets, or <see langword="null" /> under <see cref="TlsClientOptions.Insecure" />.
    /// <see cref="SslStream" /> exposes no TLS records, so no <see cref="TlsMessageEvent" /> is
    /// reported (ADR-0085), except in the Schannel build after a TLS 1.3 handshake: each session
    /// ticket record <see cref="SessionTicketRecordDetector" /> finds before the first
    /// application data is reported, from the connection's first read, as a received
    /// <c>NewSessionTicket</c> (ADR-0309, BL-1089).
    /// </para>
    /// </remarks>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="isProxy">
    /// <see langword="true" /> when the handshake is with an HTTPS proxy rather than the origin.
    /// </param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the three-argument overload describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        bool isProxy,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy, [], cancellationToken);

    /// <summary>
    /// Performs the origin's client handshake, offering <paramref name="applicationProtocols" /> through ALPN, as
    /// the six-argument overload does with <c>isProxy</c> <see langword="false" /> (ADR-1066).
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="applicationProtocols">The protocols to offer through ALPN, in preference order.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the three-argument overload describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        IReadOnlyList<string> applicationProtocols,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy: false, applicationProtocols, cancellationToken);

    /// <summary>
    /// Performs the client handshake as
    /// <see cref="AuthenticateAsClientAsync(IConnection, string, ITransferEvents, bool, CancellationToken)" />
    /// does, offering <paramref name="applicationProtocols" /> through ALPN unless
    /// <see cref="TlsClientOptions.UseAlpn" /> is off (<c>--no-alpn</c>), in which case the
    /// handshake carries no ALPN extension (BL-490).
    /// </summary>
    /// <remarks>
    /// The <see cref="TlsHandshakeEvent" /> names what was offered and what the server
    /// selected, <see langword="null" /> when it selected nothing, so <c>-v</c> prints curl's
    /// <c>ALPN:</c> lines, and none when nothing was offered.
    /// </remarks>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="isProxy">
    /// <see langword="true" /> when the handshake is with an HTTPS proxy rather than the origin.
    /// </param>
    /// <param name="applicationProtocols">The protocols to offer through ALPN, in preference order.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the three-argument overload describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        bool isProxy,
        IReadOnlyList<string> applicationProtocols,
        CancellationToken cancellationToken) =>
        AuthenticateWithAsync(isProxy ? _verification.ForProxy() : _verification, plaintext, targetHost, events, isProxy, applicationProtocols, plaintext?.TlsSessionPeer, cancellationToken);

    /// <summary>
    /// Performs the handshake as the overload without a log does, its below-anchor revocation
    /// list fetches writing their failures to <paramref name="diagnosticLog" /> and ending when
    /// <paramref name="cancellationToken" />, the connect's limit, does (BL-5428).
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="isProxy"><see langword="true" /> when the handshake is with an HTTPS proxy.</param>
    /// <param name="applicationProtocols">The protocols to offer through ALPN, in preference order.</param>
    /// <param name="diagnosticLog">The connect target's diagnostic log.</param>
    /// <param name="sessionPeer">The server and route a TLS session of this handshake belongs to, or <see langword="null" /> to offer and keep none.</param>
    /// <param name="cancellationToken">Cancels the handshake at the connect's limit.</param>
    /// <returns>The same result the overload without a log returns.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        bool isProxy,
        IReadOnlyList<string> applicationProtocols,
        IDiagnosticLog diagnosticLog,
        TlsSessionPeer? sessionPeer,
        CancellationToken cancellationToken) =>
        AuthenticateWithAsync(_verification.ForHandshake(diagnosticLog, cancellationToken, isProxy), plaintext, targetHost, events, isProxy, applicationProtocols, sessionPeer, cancellationToken);

    // The Schannel build writes its ALPN offer before it sends the ClientHello, so a handshake that never finishes
    // still has it (curl 8.23.0 Schannel, BL-7524); the handshake's event then leaves it out.
    private void ReportSchannelAlpnOffer(ITransferEvents events, IReadOnlyList<string> offeredApplicationProtocols)
    {
        if (_matchesSchannelBuild && offeredApplicationProtocols.Count > 0)
        {
            events.ReportInfo("ALPN: curl offers " + string.Join(',', offeredApplicationProtocols));
        }
    }

    private async ValueTask<ConnectResult> AuthenticateWithAsync(
        ServerCertificateVerification verification,
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        bool isProxy,
        IReadOnlyList<string> applicationProtocols,
        TlsSessionPeer? sessionPeer,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetHost);

        // SslStream refuses a key Windows keeps in no file, so such a certificate is presented by hand (ADR-2034). TlsClientRouting
        // has chosen the hand-built client already, but for a caller that makes this provider itself.
        if (ClientCertificateLoader.LoadsKeyFromFileOrMemory(_options, _matchesSchannelBuild))
        {
            return await _handBuiltProvider.Value.AuthenticateWithAsync(verification, plaintext, targetHost, events, isProxy, applicationProtocols, sessionPeer, cancellationToken).ConfigureAwait(false);
        }

        var offeredApplicationProtocols = OfferedApplicationProtocols(applicationProtocols);
        var (cipherSuitesPolicy, cipherFailure) = CreateCipherSuitesPolicy();
        if (cipherFailure is not null)
        {
            ReportTrustBeforeCipherListFailure(events, DescribeTrust(_options, targetHost), _matchesSchannelBuild);
            await plaintext.DisposeAsync().ConfigureAwait(false);
            return FailSetup(events, cipherFailure, offeredApplicationProtocols, isProxy, _matchesSchannelBuild);
        }

        var (clientCertificates, clientCertificateFailure) = LoadClientCertificates();
        if (clientCertificateFailure is not null)
        {
            ReportTrustBeforeClientCertificateFailure(events, DescribeTrust(_options, targetHost), _matchesSchannelBuild);
            await plaintext.DisposeAsync().ConfigureAwait(false);
            return FailSetup(events, clientCertificateFailure, offeredApplicationProtocols, isProxy, _matchesSchannelBuild);
        }

        X509Certificate2? offeredCertificate = null;
        events.ReportTlsTrust(DescribeTrust(_options, targetHost) with { ReusesCredentialHandle = ReusesCredentialHandle(targetHost, plaintext.RemoteEndPoint, isProxy) });
        X509ChainPolicy? chainPolicy;
        X509Certificate2Collection anchorsBesideSystemStore;
        CertificateRevocationListFile? revocationLists;
        try
        {
            (chainPolicy, anchorsBesideSystemStore, revocationLists) = verification.ReadTrustAnchors();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            DisposeAll(clientCertificates);
            await plaintext.DisposeAsync().ConfigureAwait(false);
            var (exitCode, message) = verification.TrustAnchorsUnusable(exception);
            return FailSetup(events, ConnectResult.Failed(exitCode, message), offeredApplicationProtocols, isProxy, _matchesSchannelBuild);
        }

        ReportSchannelAlpnOffer(events, offeredApplicationProtocols);
        (CurlExitCode ExitCode, string Message)? verificationFailure = null;
        ReadOnlyMemory<byte>[] peerCertificates = [];
        var peerVerification = PeerVerification.Unobserved;
        var judgedHandshake = Unnegotiated(offeredApplicationProtocols);
        var clientCertificateSelectionCalled = false;
        var clientCertificateRequested = false;
        var peerValidated = false;
        var transport = OpenTransport(plaintext);
        transport.HoldsWritesAfterFirstRead = _matchesSchannelBuild;
        var authenticationOptions = new SslClientAuthenticationOptions
        {
            TargetHost = ServerNameIndication(targetHost),
            EnabledSslProtocols = _offeredProtocols,
            AllowTlsResume = SessionPartitions.MayResume(targetHost, sessionPeer, _options with { CaCertificateFile = verification.CaCertificateFile }),
            CertificateChainPolicy = chainPolicy,
            LocalCertificateSelectionCallback = (sender, host, local, remote, issuers) =>
            {
                // .NET calls this before the handshake too, with no server certificate, which is not a
                // request (BL-7389). The client-certificate request arrives with the server's certificate;
                // a server that then ends the handshake for want of one never reaches the validation
                // callback, yet curl judged the certificate first (STD-174, BL-5822).
                clientCertificateSelectionCalled = true;
                clientCertificateRequested |= remote is not null;
                if (remote is not null && chainPolicy is not null && verification.JudgesCertificateOnClientCertificateRequest)
                {
                    (peerCertificates, peerVerification, verificationFailure) = JudgeCertificateOfClientCertificateRequest(
                        verification, remote, chainPolicy, targetHost, anchorsBesideSystemStore, revocationLists, SentIntermediates(transport));
                }

                var selected = (ToCertificateSelection(clientCertificates, _matchesSchannelBuild, ChoseClientCertificateAutomatically()) ?? ((_, _, _, _, _) => null!))(sender, host, local, remote, issuers);
                offeredCertificate = selected as X509Certificate2;
                return selected;
            },
            CipherSuitesPolicy = cipherSuitesPolicy,
            ApplicationProtocols = ToSslApplicationProtocols(offeredApplicationProtocols),
            RemoteCertificateValidationCallback = (sender, certificate, chain, errors) =>
            {
                peerValidated = true;
                judgedHandshake = DescribeNegotiation((SslStream)sender, offeredApplicationProtocols, NamedHandshakeRecords(transport), certificate);
                peerCertificates = ListPeerCertificates(certificate, chain);
                (peerVerification, verificationFailure) = verification.Judge(
                    errors, chain, targetHost, anchorsBesideSystemStore, revocationLists, peerCertificates);
                return verificationFailure is null || verification.JudgesCertificateAfterHandshake;
            },
        };

        var sslStream = new SslStream(transport, leaveInnerStreamOpen: true);
        Exception failure;
        try
        {
            var handshakeStarted = _timeProvider.GetTimestamp();
            await AuthenticateSslStreamAsClientAsync(sslStream, authenticationOptions, cancellationToken).ConfigureAwait(false);
            ThrowWhenRefusedAfterHandshake(verification, verificationFailure);
            await transport.ReleaseHeldWritesAsync(cancellationToken).ConfigureAwait(false);
            // Where the certificate was chosen before the handshake, .NET on Linux calls no second time: sending it shows the request.
            clientCertificateRequested |= sslStream.IsMutuallyAuthenticated;
            ReadAheadUnderInsecure(transport, plaintext.IsSecure, sslStream.SslProtocol, clientCertificateRequested);
            peerVerification.ReportVerifyResult(events, isProxy, _matchesSchannelBuild);
            var handshake = DescribeHandshake(sslStream, peerVerification, offeredApplicationProtocols, NamedHandshakeRecords(transport)) with
            {
                IsProxy = isProxy,
                AlpnOfferReported = _matchesSchannelBuild,
                VerifiedHostName = VerifiedHostName(targetHost, _options.Insecure),
                CaCertificateFile = _options.CaCertificateFile,
                CaCertificateCount = CustomTrustCertificateCount(chainPolicy),
                SentCertificates = peerCertificates,
            };
            events.ReportTlsHandshake(handshake);
            NameRenegotiatedHandshake(transport.TicketRecords, handshake);
            ReportRevocationCheckIncomplete(events, peerVerification);
            var connectionCertificate = KeepOfferedOrFirst(clientCertificates, offeredCertificate);
            return ConnectResult.Connected(
                new SslStreamConnection(sslStream, transport, plaintext, connectionCertificate, TlsFailureMessages.MissingCloseNotify(_matchesSchannelBuild), matchesOpenSslBuild: !_matchesSchannelBuild)
                {
                    MatchesSchannelBuild = _matchesSchannelBuild,
                    PeerVerified = !_options.Insecure,
                    Clock = _timeProvider,
                    ServerRequestedClientCertificate = () => clientCertificateRequested,
                    TicketRecords = FollowTicketRecordsAfterHandshake(transport, sslStream.SslProtocol),
                    TicketEvents = events,
                    PeerHostName = targetHost,
                },
                new ConnectTimings(handshakeStarted, null, handshakeStarted, _timeProvider.GetTimestamp()),
                peerCertificates: peerCertificates,
                applicationProtocol: NegotiatedApplicationProtocol(sslStream.NegotiatedApplicationProtocol));
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        DisposeAll(clientCertificates);
        await DisposeAfterFailedHandshakeAsync(sslStream, plaintext).ConfigureAwait(false);
        RethrowIfCancellation(failure);
        failure = NameRecordVersion(failure, transport);
        verificationFailure = RefusalThatStands(verification, failure, verificationFailure);
        (peerVerification, verificationFailure) = JudgeFailedHandshake(
            failure, peerVerification, verificationFailure, clientCertificateSelectionCalled, peerValidated);
        peerVerification.ReportVerifyResult(events, isProxy, _matchesSchannelBuild);
        return IsRunAgainByHand(failure)
            ? AskForRedial(targetHost, failure)
            : FailHandshake(events, HandshakeWriteFailedException.Of(failure, transport), verificationFailure, judgedHandshake, peerVerification, peerCertificates, isProxy, targetHost, CustomTrustCertificateCount(chainPolicy));
    }

    /// <summary>
    /// Starts <paramref name="transport" />'s read-ahead for the Schannel build under <c>-k</c> after a TLS 1.3
    /// handshake outside a TLS tunnel, whether or not the server asked for a client certificate: curl is reading
    /// by the time such a server resets the socket at once, so it ends with the failed receive rather than a
    /// failed send (BL-7416; measured, curl 8.24.0), and it reads the alert that refuses a client certificate
    /// before the reset discards it (STD-253, BL-6440; measured, curl 8.23.0). Verifying the server, curl reads
    /// later, so no read is posted early then. After a TLS 1.2 handshake it is started only when the server asked
    /// for a client certificate, whose refusal curl reads before a reset that follows some milliseconds later (BL-7389);
    /// one it has met by the time it reads takes the refusal from it (BL-7601; both measured, curl 8.24.0).
    /// </summary>
    /// <param name="transport">The stream the TLS runs over.</param>
    /// <param name="insideTlsTunnel">Whether the transport is itself TLS, an HTTPS proxy's tunnel.</param>
    /// <param name="protocol">The negotiated protocol.</param>
    /// <param name="clientCertificateRequested">Whether the server asked for a client certificate.</param>
    /// <returns><see langword="true" /> when the read-ahead was started.</returns>
    internal bool ReadAheadUnderInsecure(ConnectionStream transport, bool insideTlsTunnel, SslProtocols protocol, bool clientCertificateRequested = false)
    {
        var mayBeRefused = protocol == SslProtocols.Tls13 || (protocol == SslProtocols.Tls12 && clientCertificateRequested);
        var readsAhead = _matchesSchannelBuild && _options.Insecure && !insideTlsTunnel && mayBeRefused;
        if (readsAhead)
        {
            transport.StartReadAhead();
        }

        return readsAhead;
    }

    // With --cacert curl's Schannel build validates the server certificate after the handshake,
    // so the validation callback lets the handshake run on and the verdict is taken once it is
    // over (STD-250, BL-6385).
    private static void ThrowWhenRefusedAfterHandshake(ServerCertificateVerification verification, (CurlExitCode ExitCode, string Message)? refusal)
    {
        if (verification.JudgesCertificateAfterHandshake && refusal is not null)
        {
            throw new CertificateRefusedAfterHandshakeException();
        }
    }

    // A handshake the server ended before it was over is exit 35 whatever the verdict on its
    // certificate, where curl validates after the handshake; only the refusal taken after a
    // finished one stands.
    private static (CurlExitCode ExitCode, string Message)? RefusalThatStands(
        ServerCertificateVerification verification,
        Exception failure,
        (CurlExitCode ExitCode, string Message)? refusal) =>
        verification.JudgesCertificateAfterHandshake && failure is not CertificateRefusedAfterHandshakeException ? null : refusal;

    private sealed class CertificateRefusedAfterHandshakeException : AuthenticationException;
    // Reports a handshake that failed for good and gives its result: the certificate's refusal
    // when there is one, otherwise the connect error.
    private ConnectResult FailHandshake(
        ITransferEvents events,
        Exception failure,
        (CurlExitCode ExitCode, string Message)? verificationFailure,
        TlsHandshakeEvent judgedHandshake,
        PeerVerification peerVerification,
        ReadOnlyMemory<byte>[] peerCertificates,
        bool isProxy,
        string targetHost,
        int caCertificateCount)
    {
        ReportFailedHandshake(
            events, judgedHandshake, verificationFailure.HasValue, peerVerification, peerCertificates, isProxy, targetHost, caCertificateCount);
        peerVerification.ReportPinnedPublicKeyRefusal(events, _matchesSchannelBuild);

        var failed = peerVerification.WithPinnedPublicKeyRefusalEchoed(TlsFailureEcho.Report(events, _matchesSchannelBuild, verificationFailure is { } rejected
            ? ConnectResult.Failed(rejected.ExitCode, rejected.Message)
            : ConnectResult.Failed(SslConnectExitCode(failure), SslConnectError(failure))));
        return _matchesSchannelBuild ? failed : ServerCertificateVerification.ListingCertificatesRefusedAfterHandshake(failed, peerCertificates);
    }

    // Schannel's UNTRUSTED_ROOT and WRONG_PRINCIPAL handshake statuses are exit 60 (STD-282); in the OpenSSL build a
    // received certificate_expired alert is exit 60 and certificate_required exit 98 (STD-526).
    private CurlExitCode SslConnectExitCode(Exception failure) => _matchesSchannelBuild
        ? TlsFailureMessages.SchannelSslConnectExitCode(failure, _offeredMaximumVersion)
        : TlsFailureMessages.OpenSslSslConnectExitCode(failure);

    /// <inheritdoc />
    ITlsProvider ITlsProviderWithHandBuiltRedial.ProviderFor(string targetHost) =>
        HostsRunByHand.ContainsKey(targetHost)
            ? HandBuiltRedialProvider ?? new HandBuiltTlsProvider(_options, _matchesSchannelBuild, _timeProvider, _certificateStore, SystemTlsRandomSource.Instance, windowsPolicy: _windowsPolicy)
            : this;

    /// <inheritdoc />
    bool ITlsProviderWithHandBuiltRedial.AsksForRedial(ConnectResult handshake) =>
        _redialRequests.TryGetValue(handshake, out _);

    // Under -k the OpenSSL build goes on past a chain that ends with error 1, which this provider
    // cannot: SslStream's handshake is already over when .NET throws (ADR-1459).
    private bool IsRunAgainByHand(Exception failure) =>
        _options.Insecure && EndedAsOpenSslError1(failure);

    private bool EndedAsOpenSslError1(Exception failure) =>
        !_matchesSchannelBuild && CertificateChainBuild.EndedHandshakeAsUnspecified(failure);

    // The connect error, for a caller with no way to dial again, marked as one TcpConnector
    // redials, the host's later handshakes running on the hand-built client.
    private ConnectResult AskForRedial(string targetHost, Exception failure)
    {
        var result = ConnectResult.Failed(CurlExitCode.SslConnectError, SslConnectError(failure));
        HostsRunByHand[targetHost] = true;
        _redialRequests.Add(result, targetHost);
        return result;
    }

    // What a failed handshake says about the certificate: what the callbacks observed, except
    // when .NET on Linux threw from its own chain build for OpenSSL's error 1, before the
    // validation callback (ADR-1452). The OpenSSL build refuses that as verify result 1. Under -k
    // only the verify result is added: the connect error stands until the redial (ADR-1459).
    // A handshake the server ended after asking for a client certificate, before the validation
    // callback ran, ends in the OpenSSL build as the alert's connect error with verify result 1,
    // whatever the early judgment of the certificate found, with --cacert, without it and under
    // -k (measured with curl 8.18.0, OpenSSL 3.5.5, against openssl s_server -Verify 1; BL-6272).
    // The judgement is taken whenever the selection callback ran, which .NET does before any handshake too, so a
    // handshake that fails before the validation callback ran for any other reason (an unusable
    // --sigalgs, a --cert-status the server cannot answer) is the same, since curl's result starts
    // at 1 and only a finished verification changes it (STD-400, BL-6632). A chain curl 8.24.0's OpenSSL build refuses
    // inside the handshake is refused before the server can end it, so that refusal stands: exit 60 and its verify
    // result (measured with curl 8.24.0 against openssl s_server -Verify 1, TLS 1.2 and 1.3; STD-471, BL-6880).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Refusal) JudgeFailedHandshake(
        Exception failure,
        PeerVerification observed,
        (CurlExitCode ExitCode, string Message)? refusal,
        bool clientCertificateSelectionCalled,
        bool peerValidated)
    {
        if (!_matchesSchannelBuild && clientCertificateSelectionCalled && !peerValidated)
        {
            return OfHandshakeEndedAtClientCertificateRequest(observed, refusal);
        }

        if (!EndedAsOpenSslError1(failure))
        {
            return (observed, refusal);
        }

        return (
            new PeerVerification(false, OpenSslVerifyResult.Unspecified, []),
            _options.Insecure ? null : (CurlExitCode.PeerFailedVerification, TlsFailureMessages.OpenSslUnspecifiedVerificationRefusal));
    }

    // The OpenSSL build's judgement of a handshake the server ended after asking for a client certificate: a chain refused
    // inside the handshake stands; anything else is the alert's connect error with verify result 1 (BL-6272, BL-6880).
    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Refusal) OfHandshakeEndedAtClientCertificateRequest(
        PeerVerification observed,
        (CurlExitCode ExitCode, string Message)? refusal) =>
        refusal is { } refused && ServerCertificateVerification.IsRefusedInHandshake(refused.Message)
            ? (observed, refusal)
            : (observed with { Verified = false, VerifyResult = OpenSslVerifyResult.Unspecified }, null);

    /// <summary>
    /// Judges the server certificate when the server asks for a client certificate, before the
    /// handshake can end for want of one: a server that then ends it never reaches the
    /// validation callback, yet curl's Schannel build judged the certificate first, exit 60
    /// (STD-174, BL-5822). The chain is built from the trust anchors and the intermediates the
    /// server's Certificate message carried (STD-250, BL-6210), as the validation callback's is.
    /// </summary>
    /// <param name="verification">What judges the certificate.</param>
    /// <param name="remote">The server's certificate.</param>
    /// <param name="chainPolicy">The trust anchors the chain is built against.</param>
    /// <param name="targetHost">The host the certificate is checked against.</param>
    /// <param name="anchorsBesideSystemStore">The <c>--capath</c> roots trusted beside the system store.</param>
    /// <param name="revocationLists">The <c>--crlfile</c> lists, or <see langword="null" />.</param>
    /// <param name="intermediatesSent">The certificates after the server's own that its Certificate message carried, when readable.</param>
    /// <returns>What the server sent, the observation and the failure, or <see langword="null" /> to accept.</returns>
    internal static (ReadOnlyMemory<byte>[] PeerCertificates, PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) JudgeCertificateOfClientCertificateRequest(
        ServerCertificateVerification verification,
        X509Certificate remote,
        X509ChainPolicy chainPolicy,
        string targetHost,
        X509Certificate2Collection anchorsBesideSystemStore,
        CertificateRevocationListFile? revocationLists,
        IReadOnlyList<byte[]> intermediatesSent)
    {
        var policy = chainPolicy.Clone();
        foreach (var intermediate in intermediatesSent)
        {
            policy.ExtraStore.Add(X509CertificateLoader.LoadCertificate(intermediate));
        }

        using var chain = new X509Chain { ChainPolicy = policy };
        var errors = CertificateChainBuild.Build(chain, X509CertificateLoader.LoadCertificate(remote.GetRawCertData()))
            ? SslPolicyErrors.None
            : SslPolicyErrors.RemoteCertificateChainErrors;
        var peerCertificates = ListPeerCertificates(remote, chain);
        var (observed, failure) = verification.Judge(errors, chain, targetHost, anchorsBesideSystemStore, revocationLists, peerCertificates);
        return (peerCertificates, observed, failure);
    }

    /// <summary>
    /// Decides whether the server certificate is accepted, and if not, what curl says.
    /// </summary>
    /// <param name="errors">What <see cref="SslStream" /> found wrong.</param>
    /// <param name="chain">The chain it built, if a certificate was presented.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <param name="anchorsBesideSystemStore">
    /// Roots trusted in addition to the system store, from <c>--capath</c> without
    /// <c>--cacert</c>.
    /// </param>
    /// <returns>
    /// <see langword="null" /> to accept the certificate, otherwise the exit code and message:
    /// exit 60, except in the Schannel build without <c>--cacert</c>, where a certificate
    /// that is only out of date fails the handshake itself, exit 35.
    /// </returns>
    internal (CurlExitCode ExitCode, string Message)? VerifyPeer(
        SslPolicyErrors errors,
        X509Chain? chain,
        string targetHost,
        X509Certificate2Collection anchorsBesideSystemStore) =>
        _verification.VerifyPeer(errors, chain, targetHost, anchorsBesideSystemStore);

    /// <summary>
    /// Lists what the server sent, as curl's Schannel build does: the server's own
    /// certificate first, then the chain's extra store, which is where
    /// <see cref="SslStream" /> puts the other certificates the server sent, in the order
    /// sent. A copy of the server's own certificate there is not listed twice.
    /// </summary>
    /// <param name="certificate">The server's certificate, <see langword="null" /> when it sent none.</param>
    /// <param name="chain">The chain built for it, <see langword="null" /> when there is none.</param>
    /// <returns>The DER encodings; empty when the server sent no certificate.</returns>
    internal static ReadOnlyMemory<byte>[] ListPeerCertificates(X509Certificate? certificate, X509Chain? chain)
    {
        if (certificate is null)
        {
            return [];
        }

        var serverCertificate = certificate.GetRawCertData();
        var sent = new List<ReadOnlyMemory<byte>> { serverCertificate };
        foreach (var other in chain?.ChainPolicy.ExtraStore ?? [])
        {
            if (!other.RawData.AsSpan().SequenceEqual(serverCertificate))
            {
                sent.Add(other.RawData);
            }
        }

        return [.. sent];
    }

    // Each ticket the Schannel build renegotiates for checks this handshake's certificate again (BL-4067).
    private static void NameRenegotiatedHandshake(SessionTicketRecordDetector? ticketRecords, TlsHandshakeEvent handshake) =>
        ticketRecords?.TicketMessage = SessionTicketRecordDetector.NewSessionTicketReceived with { RenegotiatedHandshake = handshake };

    // The certificates after the server's own that its Certificate message carried, none when unreadable; OpenTransport always sets the reader.
    private static IReadOnlyList<byte[]> SentIntermediates(ConnectionStream transport) =>
        transport.HandshakeRecords!.SentIntermediateCertificates;

    // Only the OpenSSL build reports the group and signature names the records give (BL-4041).
    private ServerHandshakeRecordReader? NamedHandshakeRecords(ConnectionStream transport) =>
        _matchesSchannelBuild ? null : transport.HandshakeRecords;

    // The Schannel build watches the records read for TLS 1.3 session tickets (BL-1089); the
    // OpenSSL build reads the handshake records for the group and signature names (BL-4041).
    private ConnectionStream OpenTransport(IConnection plaintext) => new(plaintext)
    {
        TicketRecords = _matchesSchannelBuild ? new SessionTicketRecordDetector() : null,
        HandshakeRecords = new ServerHandshakeRecordReader(),
    };

    /// <summary>
    /// Keeps the transport's <see cref="SessionTicketRecordDetector" /> watching after a TLS 1.3
    /// handshake, the only version whose tickets curl's Schannel build reports (measured with
    /// <c>--tls-max 1.2</c>, BL-1089), and drops it otherwise.
    /// </summary>
    /// <param name="transport">The stream the handshake ran over.</param>
    /// <param name="negotiated">The version the handshake negotiated.</param>
    /// <returns>The detector still watching, or <see langword="null" /> when none is.</returns>
    internal static SessionTicketRecordDetector? FollowTicketRecordsAfterHandshake(ConnectionStream transport, SslProtocols negotiated)
    {
        if (negotiated == SslProtocols.Tls12)
        {
            // TLS 1.2 has no tickets to report, but its alert records stay in the clear: the server's close_notify is told by its type (STD-343).
            transport.TicketRecords?.WatchAlertRecordsOnly();
        }
        else if (negotiated != SslProtocols.Tls13)
        {
            transport.TicketRecords = null;
        }

        transport.TicketRecords?.MarkHandshakeComplete();
        return transport.TicketRecords;
    }

    private static TlsHandshakeEvent DescribeHandshake(
        SslStream sslStream,
        PeerVerification peerVerification,
        IReadOnlyList<string> offeredApplicationProtocols,
        ServerHandshakeRecordReader? handshakeRecords) => new()
        {
            NegotiatedGroupName = handshakeRecords?.GroupName,
            PeerSignatureTypeName = handshakeRecords?.PeerSignatureTypeName(KeyAlgorithmOf(sslStream.RemoteCertificate)),
            ProtocolVersion = sslStream.SslProtocol,
            CipherSuite = sslStream.NegotiatedCipherSuite,
            NegotiatedApplicationProtocol = NegotiatedApplicationProtocol(sslStream.NegotiatedApplicationProtocol),
            OfferedApplicationProtocols = offeredApplicationProtocols,
            ServerCertificate = sslStream.RemoteCertificate as X509Certificate2,
            CertificateVerified = peerVerification.Verified,
            CertificateVerifyResult = peerVerification.VerifyResult,
            PeerCertificateChain = [.. peerVerification.Chain.Select(der => X509CertificateLoader.LoadCertificate(der.Span))],
            PinnedPublicKeyHash = peerVerification.PinnedPublicKeyHash,
        };

    /// <summary>
    /// Gives the OID of a certificate's public key algorithm, which names the server's TLS 1.3
    /// signature type (BL-4041).
    /// </summary>
    /// <param name="certificate">The server's certificate, or <see langword="null" /> when it sent none.</param>
    /// <returns>The OID, or <see langword="null" /> when there is no certificate.</returns>
    internal static string? KeyAlgorithmOf(X509Certificate? certificate) => certificate?.GetKeyAlgorithm();

    // What a handshake that failed before the certificate was judged reports: only the offer.
    private static TlsHandshakeEvent Unnegotiated(IReadOnlyList<string> offeredApplicationProtocols) => new()
    {
        ProtocolVersion = SslProtocols.None,
        CipherSuite = null,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = offeredApplicationProtocols,
        ServerCertificate = null,
        CertificateVerified = false,
    };

    // What was negotiated by the time the certificate is judged, kept for a handshake the
    // judgement then fails; the certificate's own facts are added after (BL-1149).
    private static TlsHandshakeEvent DescribeNegotiation(SslStream sslStream, IReadOnlyList<string> offeredApplicationProtocols, ServerHandshakeRecordReader? handshakeRecords, X509Certificate? remoteCertificate) =>
        Unnegotiated(offeredApplicationProtocols) with
        {
            ProtocolVersion = sslStream.SslProtocol,
            CipherSuite = sslStream.NegotiatedCipherSuite,
            NegotiatedApplicationProtocol = NegotiatedApplicationProtocol(sslStream.NegotiatedApplicationProtocol),
            NegotiatedGroupName = handshakeRecords?.GroupName,
            PeerSignatureTypeName = handshakeRecords?.PeerSignatureTypeName(KeyAlgorithmOf(remoteCertificate)),
        };

    /// <summary>
    /// Reports the <c>-v</c> lines curl prints before a failed handshake as a
    /// <see cref="TlsHandshakeEvent.Failed" /> event (ADR-0363, BL-1149), in both builds: the
    /// Schannel build prints its ALPN offer before the ClientHello, and the OpenSSL build every
    /// line of a handshake it finished before curl refused the certificate or the pin, or only the
    /// ALPN offer when the handshake failed without refusing either, inside OpenSSL (exit 35, BL-1178).
    /// </summary>
    /// <param name="events">Where the event goes.</param>
    /// <param name="judgedHandshake">What was negotiated when the certificate was judged.</param>
    /// <param name="certificateRefused">Whether the certificate or the pin was refused.</param>
    /// <param name="peerVerification">What the judgement found.</param>
    /// <param name="peerCertificates">The DER of what the server sent, its own first.</param>
    /// <param name="isProxy">Whether the handshake was with an HTTPS proxy.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <param name="caCertificateCount">
    /// How many certificates the <c>--cacert</c> file added; reported only when the certificate was
    /// refused, because the Schannel build loads the file just before it judges the chain (STD-284, BL-6441).
    /// </param>
    internal void ReportFailedHandshake(
        ITransferEvents events,
        TlsHandshakeEvent judgedHandshake,
        bool certificateRefused,
        PeerVerification peerVerification,
        ReadOnlyMemory<byte>[] peerCertificates,
        bool isProxy,
        string targetHost,
        int caCertificateCount)
    {
        var negotiated = certificateRefused ? judgedHandshake : Unnegotiated(judgedHandshake.OfferedApplicationProtocols);
        // A refused pin ends the handshake before the Schannel build loads the CA file (BL-6497).
        var loadedCaCertificates = certificateRefused && !peerVerification.PinnedPublicKeyRefused;
        events.ReportTlsHandshake(negotiated with
        {
            ServerCertificate = HandBuiltTlsProvider.ServerCertificateOf(peerCertificates),
            CertificateVerified = peerVerification.Verified,
            CertificateVerifyResult = peerVerification.VerifyResult,
            PeerCertificateChain = [.. peerVerification.Chain.Select(der => X509CertificateLoader.LoadCertificate(der.Span))],
            PinnedPublicKeyHash = peerVerification.PinnedPublicKeyHash,
            IsProxy = isProxy,
            AlpnOfferReported = _matchesSchannelBuild,
            VerifiedHostName = VerifiedHostName(targetHost, _options.Insecure),
            CaCertificateFile = loadedCaCertificates ? _options.CaCertificateFile : null,
            CaCertificateCount = loadedCaCertificates ? caCertificateCount : 0,
            HostNameMismatched = peerVerification.HostNameMismatched,
            Failed = true,
        });
    }

    /// <summary>
    /// Names the protocol the server selected through ALPN, as curl's <c>ALPN: server accepted</c>
    /// line names it.
    /// </summary>
    /// <param name="negotiated">What <see cref="SslStream.NegotiatedApplicationProtocol" /> returned.</param>
    /// <returns>The protocol's name, or <see langword="null" /> when the server selected none.</returns>
    internal static string? NegotiatedApplicationProtocol(SslApplicationProtocol negotiated) =>
        negotiated.Protocol.IsEmpty ? null : negotiated.ToString();

    /// <summary>
    /// Turns the protocols to offer through ALPN into the list
    /// <see cref="SslClientAuthenticationOptions.ApplicationProtocols" /> takes.
    /// </summary>
    /// <param name="applicationProtocols">The protocols, in preference order.</param>
    /// <returns>
    /// <see langword="null" />, which sends no ALPN extension, when there are none; otherwise
    /// the protocols in the same order.
    /// </returns>
    internal static List<SslApplicationProtocol>? ToSslApplicationProtocols(IReadOnlyList<string> applicationProtocols) =>
        applicationProtocols.Count == 0
            ? null
            : [.. applicationProtocols.Select(protocol => new SslApplicationProtocol(protocol))];

    // What the handshake offers through ALPN: the connection's protocols, or none under --no-alpn.
    private IReadOnlyList<string> OfferedApplicationProtocols(IReadOnlyList<string> applicationProtocols)
    {
        ArgumentNullException.ThrowIfNull(applicationProtocols);

        return _options.UseAlpn ? applicationProtocols : [];
    }

    /// <summary>
    /// Describes the trust a handshake with <paramref name="options" /> verifies against, as
    /// both TLS clients report it before the handshake: <c>-k</c>, the <c>--cacert</c> file or
    /// else <see cref="OpenSslDefaultCaCertificateFile" />, the <c>--capath</c> directory or else <see cref="OpenSslDefaultCaCertificateDirectory" />,
    /// <c>--ssl-auto-client-cert</c>, and whether <paramref name="targetHost" /> is an IP address.
    /// </summary>
    /// <param name="options">The handshake's settings.</param>
    /// <param name="targetHost">The host the handshake connects to; an IPv6 literal may keep its brackets.</param>
    /// <returns>The event.</returns>
    internal static TlsTrustEvent DescribeTrust(TlsClientOptions options, string targetHost) => new()
    {
        UsesAutomaticClientCertificate = options.AutoClientCertificate,
        HasCipherList = GivesUpTls13ForCipherList(options),
        CipherSelection = options.MinimumVersion == TlsVersion.Tls13 ? null : options.Ciphers,
        Tls13CipherSelection = Tls13CipherSelectionOf(options),
        TargetsIpAddress = IPAddress.TryParse(targetHost.Trim('[', ']'), out _),
        VerifiesPeer = !options.Insecure,
        CaCertificateFile = options.CaCertificateFile ?? OpenSslDefaultCaCertificateFile,
        CaCertificateDirectory = options.CaCertificateDirectory ?? OpenSslDefaultCaCertificateDirectory,
        CertificateRevocationListFile = options.CertificateRevocationListFile,
        HasCaCertificateBlob = options.CaCertificateBlob is not null,
    };

    /// <summary>Whether <c>--ciphers</c> makes curl's Schannel build offer TLS 1.2 at most, where it would offer TLS 1.3 beside an earlier version without it.</summary>
    /// <param name="options">The handshake's settings, as given.</param>
    /// <returns><see langword="true" /> when the Schannel build's <c>-v</c> warns of it.</returns>
    internal static bool GivesUpTls13ForCipherList(TlsClientOptions options) =>
        options.Ciphers is not null
        && options.MinimumVersion != TlsVersion.Tls13
        && options.MaximumVersion is TlsVersion.SystemDefault or TlsVersion.Tls13;

    private static string? Tls13CipherSelectionOf(TlsClientOptions options) =>
        options.MaximumVersion is TlsVersion.SystemDefault or TlsVersion.Tls13 ? options.Tls13Ciphers : null;

    private static int CustomTrustCertificateCount(X509ChainPolicy? chainPolicy) => chainPolicy?.CustomTrustStore.Count ?? 0;

    // A certificate --ssl-revoke-best-effort accepted with its revocation status offline or
    // unknown is a warning in the diagnostic log (ADR-0222, decision 2; BL-968), which only
    // TcpConnector's capturing events collect; curl prints nothing for it.
    private static void ReportRevocationCheckIncomplete(ITransferEvents events, PeerVerification peerVerification)
    {
        if (peerVerification.RevocationCheckIncomplete && events is HandshakeCapturingTransferEvents capturing)
        {
            capturing.ReportRevocationCheckIncomplete();
        }
    }

    /// <summary>
    /// The OpenSSL build's verify result is 1 (unspecified) when its TLS setup fails before the handshake
    /// starts: a <c>--ciphers</c> or <c>--curves</c> it refuses (exit 59), a <c>--cert</c> or <c>--key</c>
    /// it cannot load (exit 58 or 43), or a <c>--crlfile</c> it cannot load (exit 82). curl sets the result
    /// to 1 when it creates the TLS context, before any of these steps (STD-180, BL-5830; STD-345, BL-6500; STD-400, BL-6632).
    /// </summary>
    /// <param name="events">Where the verify result is reported.</param>
    /// <param name="exitCode">The exit code of the failed setup.</param>
    /// <param name="isProxy">Whether the handshake is with an HTTPS proxy.</param>
    /// <param name="matchesSchannelBuild">Whether the Schannel build is reproduced.</param>
    internal static void ReportTlsSetupFailure(ITransferEvents events, CurlExitCode exitCode, bool isProxy, bool matchesSchannelBuild)
    {
        if (!matchesSchannelBuild && IsTlsSetupFailure(exitCode))
        {
            events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, isProxy);
        }
    }

    /// <summary>
    /// Reports a TLS setup step that failed before the handshake started: the OpenSSL build's verify result, or the
    /// Schannel build's <c>failf</c> echo of the message, which after a <c>--cacert</c> file that cannot be read
    /// follows the ALPN offer (STD-441, measured with curl 8.23.0).
    /// </summary>
    /// <param name="events">Where the lines go.</param>
    /// <param name="failure">The failed setup's result.</param>
    /// <param name="offeredApplicationProtocols">The protocols the handshake would have offered through ALPN.</param>
    /// <param name="isProxy">Whether the handshake is with an HTTPS proxy.</param>
    /// <param name="matchesSchannelBuild">Whether the Schannel build is reproduced.</param>
    /// <returns><paramref name="failure" />, marked as echoed when the message was written.</returns>
    internal static ConnectResult FailSetup(
        ITransferEvents events,
        ConnectResult failure,
        IReadOnlyList<string> offeredApplicationProtocols,
        bool isProxy,
        bool matchesSchannelBuild)
    {
        ReportTlsSetupFailure(events, failure.ExitCode, isProxy, matchesSchannelBuild);
        if (matchesSchannelBuild && failure.ExitCode == CurlExitCode.SslCacertBadfile)
        {
            events.ReportTlsHandshake(Unnegotiated(offeredApplicationProtocols) with { Failed = true });
        }

        return TlsFailureEcho.ReportSetupFailure(events, failure);
    }

    // The exits a TLS setup step fails with before the handshake starts.
    private static bool IsTlsSetupFailure(CurlExitCode exitCode) =>
        exitCode is CurlExitCode.SslCrlBadfile or CurlExitCode.SslCacertBadfile or CurlExitCode.SslCipher or CurlExitCode.SslCertProblem or CurlExitCode.BadFunctionArgument;

    /// <summary>
    /// Reports, in the Schannel build only, the trust curl's Schannel build writes before a
    /// <c>--cert</c> that does not load: its <c>schannel_acquire_credential_handle</c> writes
    /// whether the client certificate is picked automatically, then fails on the certificate,
    /// before <c>schannel_connect_step1</c> would write the SNI line, so the event carries
    /// <see cref="TlsTrustEvent.TargetsIpAddress" /> <see langword="false" /> whatever the host
    /// (measured with curl 8.21.0, BL-1088, ADR-0305). The OpenSSL build reports nothing.
    /// </summary>
    /// <param name="events">Where the trust is reported.</param>
    /// <param name="trust">The trust the handshake would verify against.</param>
    /// <param name="matchesSchannelBuild">Whether the Schannel build is reproduced.</param>
    internal static void ReportTrustBeforeClientCertificateFailure(ITransferEvents events, TlsTrustEvent trust, bool matchesSchannelBuild)
    {
        if (matchesSchannelBuild)
        {
            events.ReportTlsTrust(trust with { TargetsIpAddress = false });
        }
    }

    /// <summary>
    /// Reports, in the Schannel build only, the trust curl writes before a <c>--ciphers</c> list it refuses: the
    /// automatic-client-certificate line and, when it would offer TLS 1.3 beside an earlier version, the less-secure-TLS
    /// warning (STD-441, STD-495, measured with curl 8.24.0 and 8.23.0, ADR-1998).
    /// </summary>
    /// <param name="events">Where the trust is reported.</param>
    /// <param name="trust">The trust the handshake would verify against.</param>
    /// <param name="matchesSchannelBuild">Whether the Schannel build is reproduced.</param>
    internal static void ReportTrustBeforeCipherListFailure(ITransferEvents events, TlsTrustEvent trust, bool matchesSchannelBuild)
    {
        if (matchesSchannelBuild)
        {
            events.ReportTlsTrust(trust with { TargetsIpAddress = false });
        }
    }

    /// <summary>
    /// Returns the host name a handshake checks the certificate against, as
    /// <see cref="TlsHandshakeEvent.VerifiedHostName" /> carries it: the target host, an IPv6
    /// literal without its brackets, or <see langword="null" /> under <c>-k</c>, which checks
    /// no host name.
    /// </summary>
    /// <param name="targetHost">The host the handshake was asked to verify.</param>
    /// <param name="insecure">Whether <c>-k</c> (or <c>--proxy-insecure</c>) is set.</param>
    /// <returns>The host name, or <see langword="null" />.</returns>
    internal static string? VerifiedHostName(string targetHost, bool insecure) =>
        insecure ? null
        : targetHost.StartsWith('[') && targetHost.EndsWith(']') ? targetHost[1..^1]
        : targetHost;

    /// <summary>
    /// Returns the name the handshake sends as SNI, as curl sends it (CGR-093, ADR-0925): the
    /// target host lowercased, without the one trailing dot a fully qualified name may carry,
    /// which RFC 6066 section 3 forbids in SNI. curl lowercases the URL host when it parses the
    /// URL, so <c>https://LOCALHOST/</c> sends <c>localhost</c>; the Host header keeps its case.
    /// </summary>
    /// <param name="targetHost">The host the handshake connects to.</param>
    /// <returns>The server name to send.</returns>
    internal static string ServerNameIndication(string targetHost)
    {
        var lowercased = targetHost.ToLowerInvariant();
        return lowercased.EndsWith('.') ? lowercased[..^1] : lowercased;
    }

    // The OpenSSL build has no credential handle.
    private bool ReusesCredentialHandle(string targetHost, EndPoint? remoteEndPoint, bool isProxy) =>
        _matchesSchannelBuild && _credentialHandlePeers.HoldsOrAdds(targetHost, remoteEndPoint, isProxy);

    // ADR-0011, ADR-0896: the Schannel build reads --ciphers as ALG_IDs and ignores
    // --tls13-ciphers; the OpenSSL build offers what they name. CipherSuitesPolicy cannot be
    // constructed on Windows, where only the tests run the OpenSSL build, so there the
    // factory builds none and the build cannot apply them.
    private (CipherSuitesPolicy? Policy, ConnectResult? Failure) CreateCipherSuitesPolicy()
    {
        if (_matchesSchannelBuild)
        {
            return (null, SchannelAlgorithmList.Refusal(_options.Ciphers, _options.MinimumVersion));
        }

        var (suites, failureMessage) = OpenSslCipherSuites.Select(_options.Ciphers, _options.Tls13Ciphers, _options.SystemPolicy);
        if (suites is null)
        {
            return failureMessage is null
                ? (CreateDefaultCipherSuitesPolicy(), null)
                : (null, ConnectResult.Failed(CurlExitCode.SslCipher, failureMessage));
        }

        var policy = CipherSuitesPolicyFactory.Create(suites);
        return policy is null
            ? (null, ConnectResult.Failed(CurlExitCode.SslCipher, OpenSslCipherSuites.Unapplied(_options.Ciphers, _options.Tls13Ciphers)))
            : (policy, null);
    }

    // No policy leaves the platform's own list (ADR-1802).
    private CipherSuitesPolicy? CreateDefaultCipherSuitesPolicy() => OffersOpenSslDefaultSuites
        ? CipherSuitesPolicyFactory.Create([.. OpenSslCipherSuites.DefaultTls13Suites, .. OpenSslCipherSuites.DefaultTls12Suites])
        : null;

    // The Schannel build with --ssl-auto-client-cert keeps every qualifying certificate of the store, so
    // the one the server's request names can be chosen at the handshake (BL-6428); every other build
    // loads the one certificate --cert names, or none.
    private (X509Certificate2[] Certificates, ConnectResult? Failure) LoadClientCertificates()
    {
        if (_matchesSchannelBuild && ChoseClientCertificateAutomatically())
        {
            return (AutomaticClientCertificate.ChooseAll(_certificateStore, _timeProvider.GetUtcNow()), null);
        }

        var (certificate, failure) = ClientCertificateLoader.Load(_options, _matchesSchannelBuild, _certificateStore, _timeProvider.GetUtcNow());
        return (certificate is null ? [] : [certificate], failure);
    }

    internal static void DisposeAll(IEnumerable<X509Certificate2> certificates)
    {
        foreach (var certificate in certificates)
        {
            certificate.Dispose();
        }
    }

    // After the handshake the connection owns the certificate the server was offered, or, when none was
    // offered, the first one loaded; every other loaded certificate is disposed.
    internal static X509Certificate2? KeepOfferedOrFirst(X509Certificate2[] certificates, X509Certificate2? offered)
    {
        var kept = offered ?? certificates.FirstOrDefault();
        DisposeAll(certificates.Where(certificate => !ReferenceEquals(certificate, kept)));
        return kept;
    }

    // Selected by callback, not given as ClientCertificateContext: on Windows SslStream opens
    // a handshake that has a certificate context with a credential handle that carries it,
    // then caches that handle as the one for "no certificate", so every later handshake
    // without --cert in the process presented it (BL-254). A callback leaves that first
    // handle anonymous, and the certificate is sent only when the server asks for one,
    // whatever issuers it names, as curl sends --cert. The OpenSSL build passes a callback
    // even without --cert: SslStream on Linux offers post_handshake_auth only when it has a
    // way to choose a certificate, and curl's OpenSSL build always offers it and answers a
    // TLS 1.3 post-handshake CertificateRequest with an empty Certificate (ADR-0956, CGR-169).
    //
    // A certificate chosen by --ssl-auto-client-cert is offered as Schannel's automatic credential
    // offers one, only when it chains to an authority the server's request names, the first of the store's qualifying certificates that does: curl 8.23.0's
    // Schannel build sent none against a server naming a CA that no certificate of the store
    // chains to, and the server ended the handshake (exit 56, BL-6423).
    internal static LocalCertificateSelectionCallback? ToCertificateSelection(IReadOnlyList<X509Certificate2> clientCertificates, bool matchesSchannelBuild, bool chosenAutomatically) =>
        clientCertificates.Count == 0 ? matchesSchannelBuild ? null : (_, _, _, _, _) => null!
        : matchesSchannelBuild && chosenAutomatically ? (_, _, _, _, issuers) => AutomaticClientCertificate.FirstAcceptedBy(clientCertificates, issuers)!
        : (_, _, _, _, _) => clientCertificates[0];

    private bool ChoseClientCertificateAutomatically() =>
        _options is { AutoClientCertificate: true, ClientCertificate: null, ClientCertificateBlob: null };

    private string SslConnectError(Exception failure) => _matchesSchannelBuild
        ? TlsFailureMessages.SchannelSslConnectError(failure, _offeredMaximumVersion)
        : TlsFailureMessages.OpenSslSslConnectError(failure);

    // A malformed first record whose header had a TLS content type and a major version above 3 is marked, since
    // SslStream's exception does not say which kind of malformed it was (STD-370, BL-6594).
    // An SSLv2-format header is named too: SslStream waits on it and reports the end of the stream (STD-407); so is a
    // first record that declares more than a record may hold, which it may report the same way (STD-497).
    internal static Exception NameRecordVersion(Exception failure, ConnectionStream transport) =>
        transport.FirstRecordVersionAboveTls && TlsFailureMessages.IsMalformedFrame(failure)
            ? new ServerRecordVersionAboveTlsException(failure, transport.FirstRecordIsAlert)
            : transport.FirstRecordIsSslv2Header ? new ServerSslv2RecordException(failure)
            : transport.FirstRecordExceedsPlaintextLimit ? new ServerRecordTooLongException(failure)
            : failure;

    // Cancellation is the one exception ITlsProvider lets escape; its stack trace is kept.
    private static void RethrowIfCancellation(Exception failure)
    {
        if (failure is not OperationCanceledException)
        {
            return;
        }

        ExceptionDispatchInfo.Throw(failure);
    }

    // Disposing an SslStream flushes its inner stream, which throws again when the
    // plaintext connection is what failed; the handshake's own failure is the one to report.
    private static async ValueTask DisposeAfterFailedHandshakeAsync(SslStream sslStream, IConnection plaintext)
    {
        try
        {
            await sslStream.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Already failed; closing it cannot fail it further.
        }

        await plaintext.DisposeAsync().ConfigureAwait(false);
    }
}

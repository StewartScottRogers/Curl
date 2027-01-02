using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Runtime.ExceptionServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The second <see cref="ITlsProvider" /> (ADR-0140): runs the client handshake with the
/// hand-built TLS client in <c>Curl.Tls.UnitLibrary</c> over the plaintext connection, for
/// the option sets <see cref="TlsClientRouting" /> sends to it. It verifies the server's
/// chain with the same <see cref="ServerCertificateVerification" />
/// <see cref="SslStreamTlsProvider" /> uses and reports the same events, warnings and failures,
/// so a user cannot tell which client ran.
/// </summary>
/// <remarks>
/// <para>
/// A range that reaches TLS 1.3 from below runs <see cref="TlsClientConnection" />, one
/// ClientHello offering TLS 1.3 and TLS 1.2 down to the minimum (TLS 1.2 when none is
/// given), continued on the version the server picks (ADR-0205); a TLS 1.3 minimum runs
/// <see cref="Tls13ClientConnection" />; a range whose ceiling is TLS 1.2, 1.1 or 1.0 runs
/// <see cref="Tls12ClientConnection" /> offering every version from the minimum (TLS 1.0
/// when none is given) to the ceiling (ADR-0162). When the cipher options leave no suite
/// the client can run for one side of a spanning range, the other side runs alone, except
/// that the OpenSSL build refuses a range reaching TLS 1.3 with no TLS 1.3 suite left, as
/// OpenSSL does (STD-434, BL-6691). The
/// ClientHello carries the target host in <c>server_name</c> unless it is an IP address,
/// the connection's protocols through ALPN unless <c>--no-alpn</c>, and the <c>--cert</c>
/// certificate when the server asks for one and its key is RSA or ECDSA.
/// </para>
/// <para>
/// Failures are the <see cref="SslStreamTlsProvider" />'s: exit 58 or 43 for a
/// <c>--cert</c> that does not load, 59 for <c>--ciphers</c> the build refuses or cannot
/// apply, 77 for an unusable <c>--cacert</c>, 60 (or the Schannel build's 35 for an expired
/// certificate) for a certificate that does not verify, and 35 for any other handshake
/// failure, with the text <see cref="TlsFailureMessages" /> gives each build. With
/// <c>--cert-status</c> it also asks for the server's stapled OCSP response, and one that
/// does not vouch for the certificate is exit 91 on every platform, with the text
/// <see cref="CertificateStatusFailureMessages" /> gives (ADR-0191).
/// </para>
/// </remarks>
public sealed class HandBuiltTlsProvider : IHandshakeReportingTlsProvider, ITlsProviderWithWarnings, ISystemStoreTrustTlsProvider, IInsecureIgnoringTlsProvider
{
    /// <inheritdoc />
    TlsClientRoute IHandshakeReportingTlsProvider.Route => TlsClientRoute.HandBuilt;

    /// <inheritdoc />
    string? IHandshakeReportingTlsProvider.RouteReason => TlsClientRouting.Reason(_options);

    /// <summary>
    /// Gets the check a read of the Schannel build's hand-built route makes after data: whether the transport already holds bytes,
    /// which are taken in before the read returns so a <c>close_notify</c> among them is reported where Schannel reports it (STD-343).
    /// The default asks the socket under a plain connection; tests set it.</summary>
    internal Func<IConnection, bool> HasUnreadTransportBytes { get; init; } = HandBuiltTlsConnection.SocketHasUnreadBytes;

    private readonly TlsClientOptions _options;

    // Judged by the options as given, before the Schannel build's ceiling for a cipher list is applied (STD-495, ADR-1998).
    private readonly bool _givesUpTls13ForCipherList;

    // The last completed handshake with each host and port, or under ResumesOnlyFtpControlSession on
    // each connection, whose session an FTP data connection resumes.
    private readonly TlsSessionSources _sessionSources = new();

    // What is offered under Windows' own TLS settings (BL-7590, ADR-2042); the OpenSSL build has none.
    private readonly WindowsTlsOffer _windowsOffer;

    private readonly WindowsTlsPolicy? _windowsPolicy;

    private readonly bool _matchesSchannelBuild;

    private readonly TimeProvider _timeProvider;

    private readonly IClientCertificateStore _certificateStore;

    private readonly ITlsRandomSource _random;

    private readonly ServerCertificateVerification _verification;

    private readonly SchannelCredentialHandlePeers _credentialHandlePeers = new();

    private readonly TlsSessionCache? _sessions;

    private readonly IEchConfigListLookup? _echConfigs;

    /// <summary>
    /// Creates the provider for the curl build this platform usually runs: Schannel on
    /// Windows, OpenSSL elsewhere.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    public HandBuiltTlsProvider(TlsClientOptions options, TimeProvider timeProvider)
        : this(options, timeProvider, sessions: null, echConfigs: null)
    {
    }

    /// <summary>
    /// Creates the provider for the curl build this platform usually runs, offering each TLS
    /// 1.3 handshake a session from <paramref name="sessions" /> and keeping the session
    /// tickets it receives there (the run's cache, which <c>--ssl-sessions</c> also loads and saves,
    /// ADR-0319; none under <c>--no-sessionid</c>, BL-713), and finding a
    /// host's ECHConfigList for <c>--ech true</c> or <c>hard</c> without <c>ecl:</c> through
    /// <paramref name="echConfigs" /> (ADR-0327).
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    /// <param name="sessions">The run's session cache, or <see langword="null" /> to neither offer nor keep sessions.</param>
    /// <param name="echConfigs">Finds a host's ECHConfigList through DoH, or <see langword="null" /> when no DoH server is used.</param>
    public HandBuiltTlsProvider(TlsClientOptions options, TimeProvider timeProvider, TlsSessionCache? sessions, IEchConfigListLookup? echConfigs)
        : this(options, timeProvider, sessions, echConfigs, WindowsTlsPolicy.ForBuild(OperatingSystem.IsWindows()))
    {
    }

    /// <summary>
    /// Creates the provider for the curl build this platform usually runs, under another policy than this computer's: the
    /// engine that dials servers in memory has none, so what it offers them does not depend on the computer (ADR-2042).
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    /// <param name="sessions">The run's session cache, or <see langword="null" /> to neither offer nor keep sessions.</param>
    /// <param name="echConfigs">Finds a host's ECHConfigList through DoH, or <see langword="null" /> when no DoH server is used.</param>
    /// <param name="windowsPolicy">What Windows allows the Schannel build to use; everything when it is <see langword="null" />.</param>
    internal HandBuiltTlsProvider(TlsClientOptions options, TimeProvider timeProvider, TlsSessionCache? sessions, IEchConfigListLookup? echConfigs, WindowsTlsPolicy? windowsPolicy)
        : this(OpenSslSystemPolicy.AppliedTo(options, OperatingSystem.IsWindows()), OperatingSystem.IsWindows(), timeProvider, new SystemClientCertificateStore(), SystemTlsRandomSource.Instance, sessions, echConfigs, windowsPolicy)
    {
    }

    /// <summary>
    /// Creates the provider for a named curl build, so either build's behaviour can be tested
    /// on any platform.
    /// </summary>
    /// <param name="options">The settings applied to every handshake.</param>
    /// <param name="matchesSchannelBuild">
    /// <see langword="true" /> to behave like curl's Schannel build, <see langword="false" />
    /// like its OpenSSL build.
    /// </param>
    /// <param name="timeProvider">Takes the timestamps in a successful handshake's timings.</param>
    /// <param name="certificateStore">Opens the store a Schannel <c>--cert</c> store path names.</param>
    /// <param name="random">The source of the client's randoms and key shares.</param>
    /// <param name="sessions">The run's session cache, or <see langword="null" /> to neither offer nor keep sessions.</param>
    /// <param name="echConfigs">Finds a host's ECHConfigList for <c>--ech</c>, or <see langword="null" /> when no DoH server is used.</param>
    /// <param name="windowsPolicy">What Windows allows the Schannel build to use; everything when it is <see langword="null" />.</param>
    /// <exception cref="ArgumentException">
    /// <see cref="TlsClientOptions.MinimumVersion" /> is above <see cref="TlsClientOptions.MaximumVersion" />.
    /// </exception>
    internal HandBuiltTlsProvider(
        TlsClientOptions options,
        bool matchesSchannelBuild,
        TimeProvider timeProvider,
        IClientCertificateStore certificateStore,
        ITlsRandomSource random,
        TlsSessionCache? sessions = null,
        IEchConfigListLookup? echConfigs = null,
        WindowsTlsPolicy? windowsPolicy = null)
    {
        _sessions = sessions;
        _echConfigs = echConfigs;
        ArgumentNullException.ThrowIfNull(options);
        _givesUpTls13ForCipherList = SslStreamTlsProvider.GivesUpTls13ForCipherList(options);
        _windowsPolicy = windowsPolicy;
        _windowsOffer = WindowsTlsOffer.ForBuild(matchesSchannelBuild, options, windowsPolicy);
        _options = WithSecurityLevelMinimum(_windowsOffer.Options, matchesSchannelBuild);
        _ = TlsVersionRange.ToSslProtocols(options.MinimumVersion, options.MaximumVersion);
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _certificateStore = certificateStore ?? throw new ArgumentNullException(nameof(certificateStore));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _matchesSchannelBuild = matchesSchannelBuild;
        _verification = new ServerCertificateVerification(options, matchesSchannelBuild, timeProvider);
        Warnings = SslStreamTlsProvider.WarningsFor(options, matchesSchannelBuild);
    }

    /// <summary>
    /// Gets the lines curl writes to standard error for options this build ignores, as
    /// <see cref="SslStreamTlsProvider.Warnings" /> gives them.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>
    /// Gets the settings its handshakes run with, once the build's range and security level
    /// have adjusted them; adjusting them again changes nothing.
    /// </summary>
    internal TlsClientOptions Options => _options;

    /// <summary>Gets what Windows allows the Schannel build to use, as this provider was given it.</summary>
    internal WindowsTlsPolicy? WindowsPolicy => _windowsPolicy;

    /// <inheritdoc />
    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        _verification.VerifyChain(certificates, targetHost);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites)
    {
        ArgumentNullException.ThrowIfNull(runnableCipherSuites);
        if (OpenSslEngineLoad.Failure(_options.Engine, _matchesSchannelBuild) is var (engineExitCode, engineMessage))
        {
            return OwnHandshakeTerms.Refused(engineExitCode, engineMessage);
        }

        var (suites, suiteFailure) = OwnTls12HandshakeTerms.SelectCipherSuites(_options, _matchesSchannelBuild, _windowsOffer.Failure, runnableCipherSuites);
        var (allowed, windowsFailure) = OwnTls12HandshakeTerms.KeepToWindows(suites, _matchesSchannelBuild, _windowsOffer.Profile);
        var (offer, offerFailure) = OwnTls12HandshakeTerms.SelectGroupsAndSignatureSchemes(_options, _matchesSchannelBuild, _windowsOffer.Profile);
        if ((suiteFailure ?? windowsFailure ?? offerFailure) is { } refusal)
        {
            return OwnHandshakeTerms.Refused(refusal.ExitCode, refusal.ErrorMessage!);
        }

        var (loaded, certificateFailure) = LoadClientCertificate();
        return certificateFailure is not null
            ? OwnHandshakeTerms.Refused(certificateFailure.ExitCode, certificateFailure.ErrorMessage!)
            : OwnTls12HandshakeTerms.With(allowed, loaded!.Owned, WithIssuerForOwnHandshake(loaded.Presented), loaded.Chooser, _options.RequiresCertificateStatusOfOwnHandshake ? _verification.RefusalOfStapledStatus : null, offer);
    }

    // As for https, the OpenSSL build sends a lone --cert certificate with the issuer its trust anchors list (ADR-1735).
    private TlsClientCertificate? WithIssuerForOwnHandshake(TlsClientCertificate? presented) =>
        presented is null ? null : _verification.WithIssuerFromItsAnchors(presented, OpenSslSecurityLevel.Of(_options));

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnQuicHandshake() => QuicTlsOptions.TermsOfOwnHandshake(_windowsOffer.OptionsAsGiven, _matchesSchannelBuild, _verification.RefusalOfStapledStatus, _verification);

    /// <inheritdoc />
    public ITlsProvider TrustedFor(ConnectTarget target) => TcpConnector.TrustedAs(target, this);

    /// <inheritdoc />
    public ITlsProvider WithSystemStoreOnlyTrust() => WithOptions(ISystemStoreTrustTlsProvider.SystemStoreOnly(_windowsOffer.OptionsAsGiven));

    /// <inheritdoc />
    public ITlsProvider WithInsecureIgnored() => WithOptions(IInsecureIgnoringTlsProvider.InsecureIgnored(_windowsOffer.OptionsAsGiven));

    // A copy of this provider with other settings, sharing everything else it holds.
    private HandBuiltTlsProvider WithOptions(TlsClientOptions options) =>
        new(
            options,
            _matchesSchannelBuild,
            _timeProvider,
            _certificateStore,
            _random,
            _sessions,
            _echConfigs,
            _windowsPolicy);

    // A range that reaches TLS 1.3 offers it, and one whose minimum is below TLS 1.3 offers
    // TLS 1.2 and below; a range doing both offers them in one ClientHello (ADR-0162, ADR-0205).
    private bool OffersTls13 => _options.MaximumVersion is TlsVersion.SystemDefault or TlsVersion.Tls13;

    private bool OffersBelowTls13 => _options.MinimumVersion is not TlsVersion.Tls13;

    // The platform curl's measured ClientHello (ADR-0140, "Default ClientHello"; BL-820), without what Windows' settings turn off.
    private ClientHelloProfile Profile => _windowsOffer.Profile;

    private bool OffersOnlyVersionsBelowTls12 => _options.MaximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11;

    // OpenSSL 3's default security level allows no version below TLS 1.2, so the OpenSSL
    // build has nothing to offer under a lower ceiling (measured, BL-1152, ADR-0364), unless
    // --ciphers ends at @SECLEVEL=0 (measured against curl 8.18.0 OpenSSL 3.5.5, BL-3879, ADR-0364).
    private bool RefusesItsVersionRange =>
        !_matchesSchannelBuild && OffersOnlyVersionsBelowTls12 && OpenSslSecurityLevel.Of(_options) != 0;

    // Under a TLS 1.2 or later ceiling, the same security level raises a --tlsv1.0 or
    // --tlsv1.1 minimum to TLS 1.2 in the OpenSSL build, unless --ciphers ends at
    // @SECLEVEL=0: a server speaking only TLS 1.1 then alerts protocol_version (measured
    // against curl 8.18.0 OpenSSL 3.5.5, BL-3623, ADR-0364).
    private static TlsClientOptions WithSecurityLevelMinimum(TlsClientOptions options, bool matchesSchannelBuild) =>
        !matchesSchannelBuild && HasALegacyMinimumUnderAModernCeiling(options) && OpenSslSecurityLevel.Of(options) != 0
            ? options with { MinimumVersion = TlsVersion.Tls12 }
            : options;

    private static bool HasALegacyMinimumUnderAModernCeiling(TlsClientOptions options) =>
        options.MinimumVersion is TlsVersion.Tls10 or TlsVersion.Tls11
        && options.MaximumVersion is not (TlsVersion.Tls10 or TlsVersion.Tls11);

    /// <inheritdoc />
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, NoTransferEvents.Instance, cancellationToken);

    /// <summary>
    /// Performs the client handshake and, when it succeeds, reports a
    /// <see cref="TlsHandshakeEvent" /> to <paramref name="events" />.
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result <see cref="ITlsProvider.AuthenticateAsClientAsync(IConnection, string, CancellationToken)" /> describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy: false, [], cancellationToken);

    /// <summary>
    /// Performs the origin's client handshake, offering <paramref name="applicationProtocols" /> through ALPN, as
    /// the six-argument overload does with <c>isProxy</c> <see langword="false" /> (ADR-1066).
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="applicationProtocols">The protocols to offer through ALPN, in preference order.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result <see cref="ITlsProvider.AuthenticateAsClientAsync(IConnection, string, CancellationToken)" /> describes.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        IReadOnlyList<string> applicationProtocols,
        CancellationToken cancellationToken) =>
        AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy: false, applicationProtocols, cancellationToken);

    /// <summary>
    /// Performs the client handshake, offering <paramref name="applicationProtocols" /> through
    /// ALPN unless <see cref="TlsClientOptions.UseAlpn" /> is off, and reports to
    /// <paramref name="events" /> a <see cref="TlsTrustEvent" /> before the handshake and a
    /// <see cref="TlsHandshakeEvent" /> when it succeeds, as <see cref="SslStreamTlsProvider" />
    /// reports them, with the key-exchange group and peer signature type left
    /// <see langword="null" /> as that provider leaves them.
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="isProxy"><see langword="true" /> when the handshake is with an HTTPS proxy.</param>
    /// <param name="applicationProtocols">The protocols to offer through ALPN, in preference order.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result <see cref="ITlsProvider.AuthenticateAsClientAsync(IConnection, string, CancellationToken)" /> describes.</returns>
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

    /// <summary>
    /// Performs the handshake as the overload with events does, offering the session of this
    /// provider's last completed handshake with the server <paramref name="sessionSource" /> was opened for, by the same
    /// route (or with <paramref name="sessionSource" /> alone when its server is not known): its newest TLS 1.3 ticket, or its TLS 1.2
    /// session, offered beside TLS 1.3 as OpenSSL offers it. Sessions this
    /// handshake receives are kept in the run's cache under that server, as curl keys an FTP data
    /// connection's session by the control connection's. With no such handshake, or none that
    /// left a session, it offers the cache's session for that server; under
    /// <c>--no-sessionid</c> it offers none. Under
    /// <see cref="TlsClientOptions.ResumesOnlyFtpControlSession" /> it offers the session of the
    /// handshake that secured <paramref name="sessionSource" /> itself, known by both its addresses,
    /// and no other, so a connection that names itself starts afresh (ADR-1690). A server that
    /// resumes such a session sends no certificate; the result then reports the chain of the
    /// handshake the session came from.
    /// </summary>
    /// <param name="plaintext">The connection to upgrade; ownership transfers to the provider.</param>
    /// <param name="sessionSource">The connection whose session to resume; only its addresses and its <see cref="IConnection.TlsSessionPeer" /> are read.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the trust and the completed handshake are reported.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The same result the overload with events returns.</returns>
    public ValueTask<ConnectResult> AuthenticateAsClientResumingSessionOfAsync(
        IConnection plaintext,
        IConnection sessionSource,
        string targetHost,
        ITransferEvents events,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessionSource);
        return AuthenticateWithAsync(_verification, plaintext, targetHost, events, isProxy: false, [], sessionSource.TlsSessionPeer, cancellationToken, sessionSource);
    }

    // Also run by SslStreamTlsProvider for a client certificate from a file or from memory (ADR-2034).
    internal async ValueTask<ConnectResult> AuthenticateWithAsync(
        ServerCertificateVerification verification,
        IConnection plaintext,
        string targetHost,
        ITransferEvents events,
        bool isProxy,
        IReadOnlyList<string> applicationProtocols,
        TlsSessionPeer? sessionPeer,
        CancellationToken cancellationToken,
        IConnection? sessionSource = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetHost);
        ArgumentNullException.ThrowIfNull(applicationProtocols);

        WarnOfUnreadableWindowsSettings(verification.DiagnosticLog);
        var offeredApplicationProtocols = OfferedApplicationProtocols(applicationProtocols);
        var messageTrace = NewMessageTrace(events, offeredApplicationProtocols);
        var (prepared, preparationFailure, alertRecord) = await PrepareWithEchAsync(verification, events, messageTrace, targetHost, offeredApplicationProtocols, plaintext.RemoteEndPoint, isProxy, cancellationToken).ConfigureAwait(false);
        if (prepared is null)
        {
            return await FailPreparationAsync(plaintext, events, isProxy, messageTrace, preparationFailure!, alertRecord, offeredApplicationProtocols, cancellationToken).ConfigureAwait(false);
        }

        var offered = SessionToOffer(verification, plaintext, targetHost, sessionPeer, sessionSource);
        var earlyDataProtocol = EarlyDataApplicationProtocol(offered.Tls13, offeredApplicationProtocols);
        messageTrace?.ReportCipherSelection();
        ReportReusedSession(events, offered);
        ReportAlpnOffer(events, messageTrace, offered.Tls13, earlyDataProtocol);
        prepared = prepared with { Settings = prepared.Settings with { ResumptionSession = offered.Tls13, Tls12ResumptionSession = offered.Tls12, HandshakeMessageObserver = ObserverOf(messageTrace) } };
        var handshakeStarted = _timeProvider.GetTimestamp();
        var handshakeRun = new HandshakeRun(plaintext, targetHost, events, isProxy, prepared, offeredApplicationProtocols, offered)
        {
            MessageTrace = messageTrace,
            SessionSourceKey = SessionSourceKeyOfHandshake(targetHost, plaintext, sessionPeer, sessionSource),
        };
        if (prepared.TrustAnchorFailure is { } trustAnchorFailure)
        {
            return await FailTrustAnchorsAfterHelloAsync(handshakeRun, trustAnchorFailure, cancellationToken).ConfigureAwait(false);
        }

        if (earlyDataProtocol is not null)
        {
            return DeferHandshake(handshakeRun, offered.Tls13!, earlyDataProtocol, handshakeStarted);
        }

        var (handshake, failure) = await CompleteHandshakeAsync(handshakeRun, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        return failure ?? Connected(handshake!, handshakeRun, handshakeStarted);
    }

    // curl's OpenSSL build sends its ClientHello before it loads the trust anchors; when they do not load it writes the
    // trust heading and its failf text, then loads them once more as it gives up and writes both again (measured with
    // curl 8.23.0 for a --cacert and a --crlfile that are not PEM, STD-451, BL-6710). Only a traced handshake gets here.
    private async ValueTask<ConnectResult> FailTrustAnchorsAfterHelloAsync(HandshakeRun run, ConnectResult trustAnchorFailure, CancellationToken cancellationToken)
    {
        // The read after the ClientHello is refused, so the handshake always fails; only a cancellation goes on.
        Task hello = HandshakeAsync(run.MessageTrace!.TransportOver(run.Plaintext, refusesReads: true), run.Prepared.Settings, run.Prepared.Verifier, ReadOnlyMemory<byte>.Empty, cancellationToken);
        await hello.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _ = hello.Exception;
        cancellationToken.ThrowIfCancellationRequested();

        var trust = TrustOfFailedAnchors(run.TargetHost, trustAnchorFailure.ExitCode);
        run.MessageTrace!.HoldTrust(trust);
        run.MessageTrace.ReportHeld(SslProtocols.None);
        run.Events.ReportInfo(trustAnchorFailure.ErrorMessage!);
        run.Events.ReportTlsTrust(trust);
        SslStreamTlsProvider.ReportTlsSetupFailure(run.Events, trustAnchorFailure.ExitCode, run.IsProxy, matchesSchannelBuild: false);
        run.Prepared.ClientCertificate?.Dispose();
        await run.Plaintext.DisposeAsync().ConfigureAwait(false);
        return TlsFailureEcho.ReportSetupFailure(run.Events, trustAnchorFailure);
    }

    private TlsTrustEvent DescribeTrust(string targetHost) =>
        SslStreamTlsProvider.DescribeTrust(_options, targetHost) with { HasCipherList = _givesUpTls13ForCipherList };

    // The trust as far as it loaded: a --crlfile that fails follows the anchors, which are named; a --cacert that fails names nothing.
    private TlsTrustEvent TrustOfFailedAnchors(string targetHost, CurlExitCode exitCode) =>
        DescribeTrust(targetHost) with
        {
            CertificateRevocationListFile = null,
            TrustAnchorsFailedToLoad = exitCode != CurlExitCode.SslCrlBadfile,
        };

    // The OpenSSL build's message trace for -v; the Schannel build traces no messages.
    private HandBuiltHandshakeMessageTrace? NewMessageTrace(ITransferEvents events, IReadOnlyList<string> offeredApplicationProtocols) =>
        _matchesSchannelBuild ? null : new HandBuiltHandshakeMessageTrace(events, OfferedWireVersion, offeredApplicationProtocols);

    // The observer that feeds each handshake message to the trace, or none without a trace.
    private static TlsHandshakeMessageObserver? ObserverOf(HandBuiltHandshakeMessageTrace? messageTrace) =>
        messageTrace is null ? null : (direction, contentType, _, message) => messageTrace.Observe(direction, contentType, message);

    // A handshake that could not be set up: the held trust and the setup failure are reported, and the connect fails.
    // A failure OpenSSL meets inside SSL_connect sends an alert in place of the ClientHello: curl's OpenSSL build
    // traces the ALPN offer, then the alert, then the trust anchors, and leaves its verify result at 1 (measured
    // with curl 8.18.0 and OpenSSL 3.5.5, STD-434, BL-6691).
    private ValueTask<ConnectResult> FailPreparationAsync(
        IConnection plaintext,
        ITransferEvents events,
        bool isProxy,
        HandBuiltHandshakeMessageTrace? messageTrace,
        ConnectResult preparationFailure,
        byte[]? alertRecord,
        IReadOnlyList<string> offeredApplicationProtocols,
        CancellationToken cancellationToken)
    {
        messageTrace?.ReportAlertSentInPlaceOfHello(alertRecord);
        messageTrace?.ReportHeldTrust();
        preparationFailure = ReportPreparationFailure(events, preparationFailure, alertRecord is not null, isProxy, offeredApplicationProtocols);
        return FailBeforeHandshakeAsync(plaintext, preparationFailure, alertRecord, cancellationToken);
    }

    // The OpenSSL build's verify result is 1 for a setup step that fails and for a failure that sends an alert
    // in place of the ClientHello alike, since curl sets it to 1 before either; only the OpenSSL build sends such
    // an alert, and the Schannel build reports no verify result. A failure that sent the alert is echoed as curl's
    // failf writes it, after the trust anchors (curl 8.24.0, STD-499, BL-6911).
    // The Schannel build writes the failure's message too, as curl's failf does (STD-441).
    private ConnectResult ReportPreparationFailure(ITransferEvents events, ConnectResult failure, bool sentAlert, bool isProxy, IReadOnlyList<string> offeredApplicationProtocols)
    {
        if (sentAlert)
        {
            events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, isProxy);
            return TlsFailureEcho.ReportSetupFailure(events, failure);
        }

        return SslStreamTlsProvider.FailSetup(events, failure, offeredApplicationProtocols, isProxy, _matchesSchannelBuild);
    }

    // The verify result of a handshake that ran: what the verifier observed, or, in the OpenSSL build, 1 for a
    // handshake that failed before the server's certificate was judged or that the server ended, as curl's result
    // starts at 1 and only a completed handshake or a refused chain changes it (STD-400; a server's handshake_failure
    // alert, STD-434, BL-6691; one that follows a judged certificate, as when TLS 1.2 misses the client's, BL-7274).
    private void ReportVerifyResult(HandshakeRun run, HandBuiltHandshake? handshake, Exception? thrown)
    {
        var observed = run.Prepared.Verifier.Observed;
        if (!_matchesSchannelBuild && FailedBeforeAVerdictOrByThePeer(observed, handshake, thrown))
        {
            run.Events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, run.IsProxy);
            return;
        }

        if (Completed(handshake) && ResumedTheOfferedSession(handshake.Stream!))
        {
            observed = observed with { VerifyResult = run.Offered.VerifyResult };
        }

        observed.ReportVerifyResult(run.Events, run.IsProxy, _matchesSchannelBuild);
    }

    private static bool FailedBeforeAVerdictOrByThePeer(PeerVerification observed, HandBuiltHandshake? handshake, Exception? thrown) =>
        !Completed(handshake) && (ReferenceEquals(observed, PeerVerification.Unobserved) || PeerEnded(handshake, thrown));

    // The connect's result for a completed handshake.
    private ConnectResult Connected(HandBuiltHandshake handshake, HandshakeRun run, long handshakeStarted) =>
        ConnectResult.Connected(
            ConnectionOver(handshake, run),
            new ConnectTimings(handshakeStarted, null, handshakeStarted, _timeProvider.GetTimestamp()),
            peerCertificates: AuthenticatingChain(handshake.Stream!, run),
            applicationProtocol: handshake.ApplicationProtocol);

    // The chain the server proved itself with: what it sent, or, when it resumed the session offered and so sent
    // none, the chain of the handshake that session came from (none for a session from the run's cache).
    private static IReadOnlyList<ReadOnlyMemory<byte>> AuthenticatingChain(Stream stream, HandshakeRun run) =>
        ResumedTheOfferedSession(stream) ? run.Offered.Chain : run.Prepared.Verifier.PeerCertificates;

    private static bool ResumedTheOfferedSession(Stream stream) =>
        stream is Tls13ClientStream tls13 ? tls13.Handshake.IsResumed : ((Tls12ClientStream)stream).Handshake.IsResumed;

    // Runs the prepared handshake, sending earlyData first (as 0-RTT early data when the hello
    // offers it), and reports it as a connect does: the verify result, then on success the
    // handshake and the stapled status; a failure disposes the plaintext and is the result.
    private async ValueTask<(HandBuiltHandshake? Handshake, ConnectResult? Failure)> CompleteHandshakeAsync(
        HandshakeRun run,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        var (handshake, thrown) = await TryHandshakeAsync(run.Plaintext, run.Prepared, run.MessageTrace, earlyData, cancellationToken).ConfigureAwait(false);
        TraceAlertOfChainRefusedInHandshake(run);
        HoldAlertTheClientSentOfItsOwn(run, handshake?.Failure);
        run.MessageTrace?.ReportHeld(Completed(handshake) ? handshake.ProtocolVersion : HandBuiltHandshake.NegotiatedBy(run.Prepared.Verifier.Presented).ProtocolVersion);
        ReportVerifyResult(run, handshake, thrown);
        if (!Completed(handshake))
        {
            return (null, await RefuseHandshakeAsync(run, handshake, thrown).ConfigureAwait(false));
        }

        KeepReceivedSessions(run, handshake.Stream!);
        RememberSessionSource(run, handshake.Stream!);
        run.ReportedHandshake = DescribeCompletedHandshake(run, handshake) with
        {
            IsProxy = run.IsProxy,
            VerifiedHostName = SslStreamTlsProvider.VerifiedHostName(run.TargetHost, _options.Insecure),
            CaCertificateFile = _options.CaCertificateFile,
            CaCertificateCount = run.Prepared.Verifier.CaCertificateCount,
            EchResult = EchResultText.Of(_options, run.Prepared.Settings.EchConfigs, run.TargetHost, handshake.EchRetryConfigs),
            EchRetryConfigLines = EchRetryConfigsText.Grease(handshake.EchRetryConfigs),
            AlpnOfferReported = AlpnOfferReported(run),
            WasDeferredForEarlyData = run.Prepared.Settings.OfferEarlyData,
        };
        StapledCertificateStatus.ReportHandshake(run.Events, run.ReportedHandshake, handshake.CertificateStatus);
        return (handshake, null);
    }

    // The OpenSSL build lists the certificates a server sent even when they are refused after the handshake (ADR-1713).
    private async ValueTask<ConnectResult> RefuseHandshakeAsync(HandshakeRun run, HandBuiltHandshake? handshake, Exception? thrown)
    {
        ReportFailedHandshake(run, handshake, PeerEnded(handshake, thrown));
        DropSessionsOfRefusedServer(run.Offered.PeerKey, handshake);
        var observed = run.Prepared.Verifier.Observed;
        if (handshake is { Failure.CertificateStatusRejection: not null })
        {
            // The refused status ended the check before the pin was judged (ADR-1795).
            observed = observed with { PinnedPublicKeyRefused = false };
        }

        observed.ReportPinnedPublicKeyRefusal(run.Events, _matchesSchannelBuild);
        var failed = observed.WithPinnedPublicKeyRefusalEchoed(await FailAsync(run, handshake?.Failure, thrown).ConfigureAwait(false));
        return _matchesSchannelBuild ? failed : ServerCertificateVerification.ListingCertificatesRefusedAfterHandshake(failed, run.Prepared.Verifier.PeerCertificates);
    }

    // curl 8.24.0's OpenSSL build traces the alert it sends for a failure it finds itself: an unexpected_message for a record
    // it cannot accept, a decode_error for a server that closed the transport, between records too (measured with curl 8.24.0
    // on OpenSSL 3.5.10, STD-434, STD-497, ADR-1997). A record naming another major version is no TLS, so nothing is sent for it, and the alert
    // that refuses a certificate is traced where the verifier refuses it.
    private static void HoldAlertTheClientSentOfItsOwn(HandshakeRun run, TlsHandshakeFailure? failure)
    {
        if (run.MessageTrace is not { } trace)
        {
            return;
        }

        if (failure is { ReceivedRecordOfAnotherMajorVersion: true })
        {
            trace.DropRecordHeaderOfSentAlert();
        }
        else if (AlertTheClientSentOfItsOwn(failure) is { } alert)
        {
            trace.HoldAlertOfItsOwn(alert, failure!.ReadFault);
        }
    }

    private static TlsAlertDescription? AlertTheClientSentOfItsOwn(TlsHandshakeFailure? failure)
    {
        if (failure is null or { CertificateRejection: not null } or { CertificateStatusRejection: not null })
        {
            return null;
        }

        return failure switch
        {
            { Origin: TlsHandshakeFailureOrigin.AlertSent } => failure.Alert,
            { Origin: TlsHandshakeFailureOrigin.TransportClosed } => TlsAlertDescription.DecodeError,
            _ => null,
        };
    }

    // curl 8.24.0's OpenSSL build traces the alert that refuses the server's chain right after the server's Certificate
    // message, with no line for the header of the record carrying it (STD-471, BL-6880).
    private static void TraceAlertOfChainRefusedInHandshake(HandshakeRun run) =>
        run.MessageTrace?.HoldAlertRefusingChainInHandshake(run.Prepared.Verifier.AlertRefusingChainInHandshake);

    // The Schannel build prints its ALPN offer, and a refused pin's hash, before a failed
    // handshake (ADR-0363, BL-1149). The OpenSSL build prints every line of what had been
    // negotiated when the verifier was presented the chain before a refused certificate or pin,
    // and only its ALPN offer when nothing was (ADR-0371, BL-1178, BL-1202). A chain curl 8.24.0's OpenSSL build refuses
    // inside the handshake leaves nothing negotiated, so no connection or certificate line is printed (STD-471, BL-6880).
    //
    // A handshake the peer ended, with an alert, a closed connection or a reset, never reached curl's check of
    // the certificate, which the OpenSSL build runs once the handshake is over, so it prints only the offer
    // (STD-401, measured with curl 8.18.0 against a server that required a client certificate).
    private void ReportFailedHandshake(HandshakeRun run, HandBuiltHandshake? handshake, bool peerEnded)
    {
        var verifier = run.Prepared.Verifier;
        var presented = peerEnded ? null : verifier.Presented;
        var loadedCaCertificates = LoadedCaCertificates(verifier, presented);
        var described = handshake is { Stream: not null }
            ? RefusedAfterHandshakeDescription(handshake, verifier, run.OfferedApplicationProtocols)
            : DescribeHandshake(HandBuiltHandshake.NegotiatedBy(NegotiatedChain(verifier.RefusedInHandshake, handshake, presented)), verifier, run.OfferedApplicationProtocols);
        var reported = described with
        {
            AlpnOfferReported = AlpnOfferReported(run),
            IsProxy = run.IsProxy,
            VerifiedHostName = SslStreamTlsProvider.VerifiedHostName(run.TargetHost, _options.Insecure),
            CaCertificateFile = loadedCaCertificates ? _options.CaCertificateFile : null,
            CaCertificateCount = loadedCaCertificates ? verifier.CaCertificateCount : 0,
            HostNameMismatched = verifier.Observed.HostNameMismatched,
            Failed = true,
        };
        StapledCertificateStatus.ReportHandshake(run.Events, reported, StatusJudgedBeforeFailure(handshake, verifier));
    }

    // The stapled status a refused handshake got as far as: the one that refused it, or the good one before a refused pin.
    private static OcspStapleOutcome? StatusJudgedBeforeFailure(HandBuiltHandshake? handshake, HandBuiltCertificateVerifier verifier) =>
        handshake is null
            ? null
            : handshake.Failure!.CertificateStatusRejection ?? (verifier.Observed.PinnedPublicKeyRefused ? handshake.CertificateStatus : null);

    /// <summary>
    /// Gives the chain a failed handshake reports as negotiated: none when the chain was refused inside the handshake
    /// (BL-6880), and none when the server's DHE prime was, for which curl prints no connection line either (BL-7075).
    /// </summary>
    /// <param name="refusedInHandshake">Whether the verifier refused the chain inside the handshake.</param>
    /// <param name="handshake">How the handshake ended, or <see langword="null" /> when the transport failed.</param>
    /// <param name="presented">The chain the server sent, or <see langword="null" /> for none.</param>
    /// <returns><paramref name="presented" />, or <see langword="null" />.</returns>
    internal static ServerCertificateChain? NegotiatedChain(bool refusedInHandshake, HandBuiltHandshake? handshake, ServerCertificateChain? presented) =>
        refusedInHandshake || handshake is { Failure.DhePrimeTooSmall: true } ? null : presented;

    // A handshake the OpenSSL build completed and then refused: what it negotiated, and, when the chain did not verify,
    // only the certificates the server sent, since OpenSSL keeps a verified chain only for a chain that verified
    // (measured with curl 8.23.0 against a revoked leaf, STD-449, BL-6710); a name that does not match is curl's own
    // check, made on a chain that verified, so it keeps the whole chain.
    private static TlsHandshakeEvent RefusedAfterHandshakeDescription(HandBuiltHandshake handshake, HandBuiltCertificateVerifier verifier, IReadOnlyList<string> offeredApplicationProtocols)
    {
        var described = DescribeHandshake(handshake, verifier, offeredApplicationProtocols);
        return verifier.Observed.VerifyResult is null or 0 || verifier.Observed.HostNameMismatched
            ? described
            : described with { PeerCertificateChain = [.. verifier.PeerCertificates.Select(der => X509CertificateLoader.LoadCertificate(der.Span))] };
    }

    // Such a setting allows nothing of its kind (ADR-2042), so without this a handshake it ends gives no reason for it (BL-7618).
    private void WarnOfUnreadableWindowsSettings(IDiagnosticLog diagnosticLog)
    {
        if (!_matchesSchannelBuild || _windowsPolicy is null || !diagnosticLog.IsEnabled(DiagnosticLogLevel.Warning))
        {
            return;
        }

        foreach (var setting in _windowsPolicy.UnreadableSettings)
        {
            diagnosticLog.Write(DiagnosticLogLevel.Warning, DiagnosticLogComponents.Tls, $"Windows TLS setting could not be read, so nothing of its kind is allowed: {setting}");
        }
    }

    // Whether the failed handshake got as far as loading the CA file: the verifier was presented a chain, and neither
    // a refused pin nor a broken-digest signature ended the handshake before the Schannel build loads it (BL-6497, BL-6640).
    private static bool LoadedCaCertificates(HandBuiltCertificateVerifier verifier, ServerCertificateChain? presented) =>
        presented is not null && !verifier.Observed.PinnedPublicKeyRefused && !verifier.BrokenDigestSignatureRefused;

    // Whether the OpenSSL build's trace already printed the ALPN offer ahead of the ClientHello.
    private static bool AlpnOfferReported(HandshakeRun run) => run.MessageTrace?.ReportedAlpnOffer ?? false;

    // Whether the server, not this client, ended the failed handshake: it threw (the transport failed), or the
    // server's alert or a closed connection was the failure; a client's own alert answers its verifier's refusal.
    internal static bool PeerEnded(HandBuiltHandshake? handshake, Exception? thrown) =>
        thrown is not null || handshake?.Failure is { Origin: not TlsHandshakeFailureOrigin.AlertSent };

    private HandBuiltTlsConnection ConnectionOver(HandBuiltHandshake handshake, HandshakeRun run) =>
        _matchesSchannelBuild ? SchannelConnectionOver(handshake, run) : OpenSslConnectionOver(handshake, run);

    // The Schannel build reports tickets and the close it takes in through TicketEvents, and fails a read the server's
    // alert ends with its own message.
    private HandBuiltTlsConnection SchannelConnectionOver(HandBuiltHandshake handshake, HandshakeRun run)
    {
        return new(handshake.Stream!, run.Plaintext, run.Prepared.ClientCertificate, TlsFailureMessages.MissingCloseNotify(matchesSchannelBuild: true), matchesOpenSslBuild: false)
        {
            TicketEvents = run.Events,
            TraceWireVersion = HandBuiltHandshakeMessageTrace.WireVersionOf(handshake.ProtocolVersion),
            HasUnreadTransportBytes = HasUnreadTransportBytes,
            TicketMessage = SessionTicketRecordDetector.NewSessionTicketReceived with { RenegotiatedHandshake = run.ReportedHandshake },
            AlertReadFailureMessage = TlsFailureMessages.SchannelHandBuiltAlertReadFailure(peerVerified: false),
            Tls12CertificateRequested = IsTls12CertificateRequested(handshake),
            // Verifying the server, curl's Schannel build reads only after a reset that follows the alert has discarded it (STD-253, STD-408).
            // It does so under -k too once a TLS 1.2 server asked for a certificate, as from a server that closes at once (BL-7630).
            ResetAfterAlertTransport = (!_options.Insecure || IsTls12CertificateRequested(handshake)) && !run.Plaintext.IsSecure ? handshake.Transport : null,
            ReadAheadTransport = handshake.Transport,
            Clock = _timeProvider,
        };
    }

    // The OpenSSL build traces the alerts a read takes in through TraceEvents, and fails a read the server's alert ends
    // with SSL_read's text for that alert (STD-401).
    private HandBuiltTlsConnection OpenSslConnectionOver(HandBuiltHandshake handshake, HandshakeRun run) =>
        new(handshake.Stream!, run.Plaintext, run.Prepared.ClientCertificate, TlsFailureMessages.MissingCloseNotify(matchesSchannelBuild: false), matchesOpenSslBuild: true)
        {
            TraceEvents = run.Events,
            TraceWireVersion = HandBuiltHandshakeMessageTrace.WireVersionOf(handshake.ProtocolVersion),
            HasUnreadTransportBytes = HasUnreadTransportBytes,
            TicketMessage = SessionTicketRecordDetector.NewSessionTicketReceived with { RenegotiatedHandshake = run.ReportedHandshake },
            Clock = _timeProvider,
        };

    // The OpenSSL build's lines for a session it offers (openssl.c, after SSL_set_session; BL-1142),
    // with the session's ALPN protocol or '-', and its verify result in hex, as measured (BL-7319); the Schannel build prints none.
    private void ReportReusedSession(ITransferEvents events, OfferedSession offered)
    {
        if (!_matchesSchannelBuild && (offered.Tls13 is not null || offered.Tls12 is not null))
        {
            events.ReportInfo($"SSL reusing session with ALPN '{offered.Tls13?.ApplicationProtocol ?? "-"}'");
            events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"SSL verify result: {offered.VerifyResult:x}"));
        }
    }

    // Remembers a completed handshake so a later one, an FTP data connection's, can resume it;
    // nothing is remembered under --no-sessionid.
    private void RememberSessionSource(HandshakeRun run, Stream stream)
    {
        if (!_options.NoSessionId && run.SessionSourceKey is { } key)
        {
            _sessionSources.Remember(key, new TlsSessionSource(stream, AuthenticatingChain(stream, run))
            {
                VerifyResult = VerifyResultOf(run, stream),
                ServerCertificate = ServerCertificateOf(run, stream),
                NegotiatedGroup = GroupOf(run, stream),
            });
        }
    }

    // OpenSSL's code for the certificate of the full handshake behind an accepted one, which its session keeps: the offered
    // session's when it was resumed (BL-7303). Without -k only a certificate that verified is accepted.
    private uint VerifyResultOf(HandshakeRun run, Stream stream) =>
        ResumedTheOfferedSession(stream) ? run.Offered.VerifyResult
            : _options.Insecure ? run.Prepared.Verifier.Observed.VerifyResultASessionKeeps
            : 0;

    // The certificate the server proved itself with in that full handshake; none for a suite without certificates.
    private static byte[]? ServerCertificateOf(HandshakeRun run, Stream stream) =>
        ResumedTheOfferedSession(stream) ? run.Offered.ServerCertificate : LeafOf(run.Prepared.Verifier.PeerCertificates);

    // The key exchange group of that full handshake, below TLS 1.3, where a resumed handshake exchanges no key.
    private static ushort? GroupOf(HandshakeRun run, Stream stream) =>
        stream is not Tls12ClientStream tls12 ? null
            : tls12.Handshake.IsResumed ? run.Offered.NegotiatedGroup
            : tls12.Handshake.NegotiatedGroup;


    // The session cache key and the session to offer: the session source's TLS 1.2 session, else
    // its newest TLS 1.3 ticket, else the cache's session for the source's (or this) peer.
    private OfferedSession SessionToOffer(
        ServerCertificateVerification verification,
        IConnection plaintext,
        string targetHost,
        TlsSessionPeer? sessionPeer,
        IConnection? sessionSource)
    {
        var peerKey = SessionPeerKey(verification, targetHost, sessionPeer);
        if (SessionSourceOf(plaintext, targetHost, sessionSource) is { } source)
        {
            if (source.Stream is Tls12ClientStream tls12)
            {
                return new(peerKey) { Tls12 = tls12.Handshake.Session, Chain = source.PeerCertificates, VerifyResult = source.VerifyResult, ServerCertificate = source.ServerCertificate, NegotiatedGroup = source.NegotiatedGroup };
            }

            if (((Tls13ClientStream)source.Stream).Handshake.ReceivedSessions.LastOrDefault() is { } session)
            {
                return new(peerKey) { Tls13 = session, Chain = source.PeerCertificates, VerifyResult = source.VerifyResult, ServerCertificate = source.ServerCertificate };
            }
        }

        // The cache holds sessions of one kind or the other for a peer, never both.
        return HeldTls12SessionToOffer(peerKey) is { } held
            ? new(peerKey) { Tls12 = held.Session, Held = held, VerifyResult = held.VerifyResult, ServerCertificate = held.ServerCertificate, NegotiatedGroup = held.NegotiatedGroup }
            : CachedTls13SessionToOffer(peerKey) is { } cached ? new(peerKey) { Tls13 = cached, VerifyResult = cached.VerifyResult, ServerCertificate = cached.PeerCertificate }
            : new(peerKey);
    }

    // The session a handshake offers to resume, at most one of the two kinds, and the peer key its new sessions are cached under.
    private sealed record OfferedSession(string? PeerKey)
    {
        internal TlsSessionRecord? Tls13 { get; init; }

        internal Tls12Session? Tls12 { get; init; }

        // The TLS 1.2 session as the run's cache holds it; null when none is offered, or when another connection's is.
        internal HeldTls12Session? Held { get; init; }

        // The chain the server proved itself with in the handshake the session came from; none for a session from the cache.
        internal IReadOnlyList<ReadOnlyMemory<byte>> Chain { get; init; } = [];

        // OpenSSL's code for the certificate of the full handshake that made the session, the certificate, and, below TLS 1.3, its group.
        internal uint VerifyResult { get; init; }

        internal byte[]? ServerCertificate { get; init; }

        internal ushort? NegotiatedGroup { get; init; }
    }

    // The remembered handshake of the session source; none for a connection that names itself under
    // ResumesOnlyFtpControlSession, whose addresses can only be those of an earlier, closed connection.
    private TlsSessionSource? SessionSourceOf(IConnection plaintext, string targetHost, IConnection? sessionSource) =>
        sessionSource is null || (_options.ResumesOnlyFtpControlSession && ReferenceEquals(plaintext, sessionSource)) ? null
            : SessionSourceKey(targetHost, sessionSource.TlsSessionPeer, sessionSource) is { } key ? _sessionSources.Find(key)
            : null;

    // A handshake that resumes another connection's session is remembered by its own peer, any other by the peer it was given.
    private string? SessionSourceKeyOfHandshake(string targetHost, IConnection plaintext, TlsSessionPeer? sessionPeer, IConnection? sessionSource) =>
        SessionSourceKey(targetHost, sessionSource is null ? sessionPeer : plaintext.TlsSessionPeer, plaintext);

    // What a handshake is remembered by: the server and route its connection was opened for (ADR-1877), or, when those are not
    // known or under ResumesOnlyFtpControlSession, the one connection it ran on, by both ends' addresses; null, so
    // never remembered or found, when that connection does not know its own address (ADR-1690).
    private string? SessionSourceKey(string targetHost, TlsSessionPeer? peer, IConnection connection) =>
        !_options.ResumesOnlyFtpControlSession && peer is not null ? $"{TlsSessionVerificationKey.NameOf(targetHost, peer)} {peer.DialledInstead}"
            : connection.LocalEndPoint is { } local ? $"{targetHost} {connection.RemoteEndPoint} {local}"
            : null;

    // --tls-earlydata (BL-1105): the ALPN protocol of a resumed TLS 1.3 session that allows
    // early data, when the connection offers it, as curl's Curl_on_session_reuse decides; else null.
    private string? EarlyDataApplicationProtocol(TlsSessionRecord? session, IReadOnlyList<string> offeredApplicationProtocols) =>
        _options.AllowEarlyData && OffersTls13 && EarlyDataProtocolOf(session) is { } protocol && offeredApplicationProtocols.Contains(protocol)
            ? protocol
            : null;

    // The ALPN protocol of a session that allows early data, or null; the cache holds only TLS 1.3 sessions.
    private static string? EarlyDataProtocolOf(TlsSessionRecord? session) =>
        session is { MaxEarlyDataSize: > 0 } ? session.ApplicationProtocol : null;

    // The ALPN offer, or, when the first write goes as early data, how much the session allows and the one protocol then used.
    private static void ReportAlpnOffer(ITransferEvents events, HandBuiltHandshakeMessageTrace? messageTrace, TlsSessionRecord? session, string? earlyDataProtocol)
    {
        if (earlyDataProtocol is null)
        {
            messageTrace?.ReportAlpnOffer();
            return;
        }

        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"SSL session allows {session!.MaxEarlyDataSize} bytes of early data, reusing ALPN '{earlyDataProtocol}'"));
        messageTrace?.ReportDeferredHandshake(earlyDataProtocol);
    }

    // curl's deferred connect (vtls.c, ssl_connection_deferred): the connection is up at once
    // with the session's ALPN protocol, the only one the hello then offers, and the handshake
    // runs on the first write, carrying it as 0-RTT early data.
    private ConnectResult DeferHandshake(HandshakeRun run, TlsSessionRecord session, string protocol, long handshakeStarted)
    {
        var deferred = run with
        {
            Prepared = run.Prepared with { Settings = run.Prepared.Settings with { ApplicationProtocols = [protocol], OfferEarlyData = true } },
        };
        return ConnectResult.Connected(
            new EarlyDataTlsConnection(run.Plaintext, (earlyData, cancellationToken) => HandshakeWithEarlyDataAsync(deferred, session.MaxEarlyDataSize, earlyData, cancellationToken)),
            new ConnectTimings(handshakeStarted, null, handshakeStarted, _timeProvider.GetTimestamp()),
            applicationProtocol: protocol);
    }

    // The deferred handshake, with curl's early data lines (openssl.c's ossl_send_earlydata,
    // vtls.c's ssl_cf_connect_deferred); a failure is the connect's exit code and message.
    private async ValueTask<IConnection> HandshakeWithEarlyDataAsync(HandshakeRun run, uint maxEarlyDataSize, ReadOnlyMemory<byte> earlyData, CancellationToken cancellationToken)
    {
        var sent = (int)Math.Min((uint)earlyData.Length, maxEarlyDataSize);
        Action<string> report = run.MessageTrace is { } trace ? trace.HoldEarlyDataLine : run.Events.ReportInfo;
        report(string.Create(CultureInfo.InvariantCulture, $"SSL sending {sent} bytes of early data"));
        var (handshake, failure) = await CompleteHandshakeAsync(run, earlyData, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            throw new DeferredTlsHandshakeFailedException(failure.ExitCode, failure.ErrorMessage!);
        }

        var accepted = EarlyDataAccepted(handshake!.Stream!);
        ReportEarlyDataSent(run, accepted ? sent : -sent);
        run.Events.ReportInfo(accepted
            ? string.Create(CultureInfo.InvariantCulture, $"Server accepted {sent} bytes of TLS early data.")
            : "Server rejected TLS early data.");
        return ConnectionOver(handshake, run);
    }

    // %{tls_earlydata} (BL-906): openssl.c's Curl_pgrsEarlyData call, the bytes sent and
    // negative when rejected, made only for the origin's connection, never a proxy's.
    private static void ReportEarlyDataSent(HandshakeRun run, long bytes)
    {
        if (!run.IsProxy)
        {
            run.Events.ReportTlsEarlyData(bytes);
        }
    }

    // Whether the server accepted the early data; a TLS 1.2 connection accepts none.
    internal static bool EarlyDataAccepted(Stream stream) =>
        stream is Tls13ClientStream { Handshake.EarlyDataAccepted: true };

    // One connection's handshake: what it runs over, for whom, and what it reports.
    private sealed record HandshakeRun(
        IConnection Plaintext,
        string TargetHost,
        ITransferEvents Events,
        bool IsProxy,
        PreparedHandshake Prepared,
        IReadOnlyList<string> OfferedApplicationProtocols,
        OfferedSession Offered)
    {
        // The OpenSSL build's handshake message trace; the Schannel build reports none (BL-4009).
        internal HandBuiltHandshakeMessageTrace? MessageTrace { get; init; }

        // The port curl names the server by: the URL's own, else the one the connection was dialled to.
        internal int Port { get; } = Plaintext.TlsSessionPeer?.Port ?? (Plaintext.RemoteEndPoint as IPEndPoint)?.Port ?? 0;

        // What the completed handshake is remembered by, for an FTP data connection to resume; null to remember none.
        internal string? SessionSourceKey { get; init; }



        // The handshake event the run reported once it completed; the Schannel build's renegotiation lines for a
        // TLS 1.3 ticket name it, as it checks the same certificate again (BL-4067, BL-6395).
        internal TlsHandshakeEvent? ReportedHandshake { get; set; }
    }

    // The ClientHello's highest version, which OpenSSL's message callback names until the
    // server answers (ADR-0983).
    private int OfferedWireVersion => OffersTls13 ? 0x0304 : (int)ClientSettings.Tls12Maximum(_options);

    private IReadOnlyList<string> OfferedApplicationProtocols(IReadOnlyList<string> applicationProtocols) =>
        _options.UseAlpn ? applicationProtocols : [];

    private static bool Completed([NotNullWhen(true)] HandBuiltHandshake? handshake) => handshake is { Failure: null };

    // Prepare, then the --ech offer (ADR-0327): --ech hard with no usable configuration fails
    // here, before a byte is sent, and the --cert certificate is disposed.
    private async ValueTask<(PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord)> PrepareWithEchAsync(
        ServerCertificateVerification verification,
        ITransferEvents events,
        HandBuiltHandshakeMessageTrace? messageTrace,
        string targetHost,
        IReadOnlyList<string> offeredApplicationProtocols,
        EndPoint? remoteEndPoint,
        bool isProxy,
        CancellationToken cancellationToken)
    {
        var preparation = Prepare(verification, events, messageTrace, targetHost, offeredApplicationProtocols, remoteEndPoint, isProxy);
        if (preparation.Prepared is not { } prepared)
        {
            return preparation;
        }

        var echOffer = await EchOffer.DecideAsync(_options, OffersTls13, _echConfigs, targetHost, PortOf(remoteEndPoint), cancellationToken).ConfigureAwait(false);
        foreach (var line in echOffer.InfoLines)
        {
            events.ReportInfo(line);
        }

        if (echOffer.Failure is not null)
        {
            prepared.ClientCertificate?.Dispose();
            return (null, echOffer.Failure, null);
        }

        return (prepared with { Settings = prepared.Settings with { EchConfigs = echOffer.Configs, SendEchGrease = echOffer.SendGrease } }, null, null);
    }

    /// <summary>
    /// Turns the <c>--cert</c> certificate into what the hand-built client presents: the
    /// certificate, the further certificates of its file when it is a
    /// <see cref="ClientCertificateWithChain" /> (STD-518), and a signing key for its RSA or ECDSA private key, or the Ed25519, Ed448,
    /// ML-DSA or <c>id-RSASSA-PSS</c> signing key a <see cref="HandBuiltKeyCertificate" /> carries.
    /// </summary>
    /// <param name="certificate">The loaded certificate with its key, or <see langword="null" />.</param>
    /// <returns>The client certificate, or <see langword="null" /> when there is none or its key is of another kind.</returns>
    internal static TlsClientCertificate? ToTlsClientCertificate(X509Certificate2? certificate) =>
        certificate is not null && SigningKeyOf(certificate) is { } key
            ? new TlsClientCertificate([certificate.RawData, .. FurtherCertificatesOf(certificate)], key) { IsChainRefused = certificate is ClientCertificateWithChain { HasFurtherKeyBelowSecurityLevel: true } }
            : null;

    private static IReadOnlyList<byte[]> FurtherCertificatesOf(X509Certificate2 certificate) =>
        certificate is ClientCertificateWithChain withChain ? withChain.FurtherCertificates : [];

    private static TlsSigningKey? SigningKeyOf(X509Certificate2 certificate) =>
        certificate is HandBuiltKeyCertificate handBuilt ? handBuilt.SigningKey
            : certificate.GetRSAPrivateKey() is { } rsa ? new RsaTlsSigningKey(rsa)
            : certificate.GetECDsaPrivateKey() is { } ecdsa ? new EcdsaTlsSigningKey(ecdsa)
            : null;

    // The connection's peer key in the run's session cache, or null when there is no cache, when the server and route the
    // connection was opened for are not known (ADR-1877), or when, under --no-sessionid or ResumesOnlyFtpControlSession,
    // sessions are neither offered from it nor kept (BL-713, ADR-1690).
    private string? SessionPeerKey(ServerCertificateVerification verification, string targetHost, TlsSessionPeer? sessionPeer) =>
        _sessions is null || sessionPeer is null || _options.NoSessionId || _options.ResumesOnlyFtpControlSession ? null
            : TlsSessionCache.PeerKey(targetHost, sessionPeer, _options with { CaCertificateFile = verification.CaCertificateFile });

    // The session the ClientHello offers to resume: taken out of the cache, as curl takes a TLS 1.3 one.
    // One whose server certificate is out of its dates is dropped unless -k: only a full handshake refuses it (ADR-1801).
    // Under --cert-status none is offered, as curl offers none: a resumed handshake carries no certificate status.
    private TlsSessionRecord? CachedTls13SessionToOffer(string? peerKey) =>
        peerKey is not null && !_options.RequireCertificateStatus && _sessions!.Take(peerKey) is { } session && MayOfferSessionOf(session.PeerCertificate, session.VerifyResult) ? session : null;

    // The TLS 1.2 session offered, under the same conditions; it stays in the cache, as curl puts one back (BL-7291).
    private HeldTls12Session? HeldTls12SessionToOffer(string? peerKey) =>
        peerKey is not null && !_options.RequireCertificateStatus && _sessions!.FindTls12(peerKey) is { } held && MayOfferSessionOf(held.ServerCertificate, held.VerifyResult) ? held : null;

    // Without -k curl refuses a resumed handshake whose session says its certificate failed, which only an edited session file can hold.
    private bool MayOfferSessionOf(byte[]? serverCertificate, uint verifyResult) =>
        _options.Insecure || (verifyResult == 0 && ServerCertificateIsInDate(serverCertificate, _timeProvider.GetUtcNow()));

    /// <summary>
    /// Returns whether the certificate the session's server proved itself with is within its dates at
    /// <paramref name="now" />; not when the session holds none or one that does not parse.
    /// </summary>
    /// <param name="serverCertificate">The DER of the certificate the session holds, or <see langword="null" />.</param>
    /// <param name="now">The time the session would be offered.</param>
    /// <returns><see langword="true" /> when the certificate is in date.</returns>
    internal static bool ServerCertificateIsInDate(byte[]? serverCertificate, DateTimeOffset now)
    {
        if (serverCertificate is null)
        {
            return false;
        }

        try
        {
            using var certificate = X509CertificateLoader.LoadCertificate(serverCertificate);
            return certificate.NotBefore.ToUniversalTime() <= now.UtcDateTime && now.UtcDateTime <= certificate.NotAfter.ToUniversalTime();
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    // Puts each session ticket the accepted connection receives in the run's cache as it arrives, so the next connection
    // to the same peer can offer it. A TLS 1.2 connection has its one session as soon as it is accepted.
    private void KeepReceivedSessions(HandshakeRun run, Stream stream)
    {
        if (run.Offered.PeerKey is not { } peerKey)
        {
            return;
        }

        if (stream is Tls13ClientStream tls13)
        {
            var verifyResult = VerifyResultOf(run, stream);
            tls13.Handshake.SessionReceived = session => _sessions!.Add(peerKey, session with { VerifyResult = verifyResult });
        }
        else if (SessionToHold((Tls12ClientStream)stream, run) is { } held)
        {
            _sessions!.HoldTls12(peerKey, held);
        }
    }

    // A resumed handshake shows no certificate, so its session, perhaps with a new ticket, keeps the certificate and the age
    // of the cached one it resumed; a session resumed from another connection is not held.
    private HeldTls12Session? SessionToHold(Tls12ClientStream stream, HandshakeRun run) =>
        stream.Handshake.IsResumed ? ResumedSessionToHold(run.Offered.Held, stream.Handshake.Session!)
            : new HeldTls12Session(stream.Handshake.Session!, LeafOf(run.Prepared.Verifier.PeerCertificates), _timeProvider.GetUtcNow())
            {
                VerifyResult = VerifyResultOf(run, stream),
                NegotiatedGroup = stream.Handshake.NegotiatedGroup,
            };

    private static HeldTls12Session? ResumedSessionToHold(HeldTls12Session? offered, Tls12Session session) =>
        offered is null ? null : offered with { Session = session };

    // None for a suite without certificates.
    private static byte[]? LeafOf(IReadOnlyList<ReadOnlyMemory<byte>> chain) => chain.Select(certificate => certificate.ToArray()).FirstOrDefault();

    // A server that a full handshake refused loses the sessions an earlier one left, as curl removes them.
    private void DropSessionsOfRefusedServer(string? peerKey, HandBuiltHandshake? handshake)
    {
        if (peerKey is not null && handshake is not null && (handshake.Failure!.CertificateRejection is not null || handshake.Failure.CertificateStatusRejection is not null))
        {
            _sessions!.RemoveAll(peerKey);
        }
    }

    // Whether a TLS 1.0 CBC write is preceded by OpenSSL's empty application data record (ADR-0150):
    // always, unless --ssl-allow-beast or --proxy-ssl-allow-beast turns the split off (BL-713).
    internal static bool InsertsEmptyFragment(TlsClientOptions options) => !options.AllowBeast;

    // The port an ECHConfigList is looked up for: the connection's, or https's when the connection does not know its address.
    internal static int PortOf(EndPoint? remoteEndPoint) => remoteEndPoint is IPEndPoint address ? address.Port : 443;

    /// <summary>
    /// Returns the name the ClientHello carries in <c>server_name</c>: the target host, or
    /// <see langword="null" /> for an IP address, which RFC 6066 section 3 leaves out.
    /// </summary>
    /// <param name="targetHost">The host the handshake is with, an IPv6 literal in brackets or not.</param>
    /// <returns>The server name, or <see langword="null" />.</returns>
    internal static string? ServerNameFor(string targetHost) =>
        IPAddress.TryParse(targetHost.Trim('[', ']'), out _) ? null : targetHost;

    /// <summary>Loads the server's own certificate for the handshake event.</summary>
    /// <param name="peerCertificates">The DER of what the server sent, its own first.</param>
    /// <returns>The certificate, or <see langword="null" /> when the server sent none.</returns>
    internal static X509Certificate2? ServerCertificateOf(ReadOnlyMemory<byte>[] peerCertificates) =>
        peerCertificates is [var serverCertificate, ..] ? X509CertificateLoader.LoadCertificate(serverCertificate.Span) : null;

    // A resumed handshake shows no certificate and, below TLS 1.3, exchanges no key. OpenSSL answers for both from the session,
    // so curl's OpenSSL build reports the certificate again, without its chain, and the pin's hash (measured with curl 8.24.0, BL-7319).
    private TlsHandshakeEvent DescribeCompletedHandshake(HandshakeRun run, HandBuiltHandshake handshake)
    {
        var described = DescribeHandshake(handshake, run.Prepared.Verifier, run.OfferedApplicationProtocols);
        if (_matchesSchannelBuild)
        {
            return described;
        }

        if (!ResumedTheOfferedSession(handshake.Stream!))
        {
            return described with { OfferedSessionNotResumed = run.Offered.Tls13 is not null || run.Offered.Tls12 is not null };
        }

        var certificate = ReadableCertificate(run.Offered.ServerCertificate);
        return described with
        {
            ServerCertificate = certificate,
            CertificateVerified = run.Offered.VerifyResult == 0,
            CertificateVerifyResult = run.Offered.VerifyResult,
            PinnedPublicKeyHash = certificate is null ? null : PinnedPublicKey.ReportedHash(_options.PinnedPublicKey, [certificate.RawData]),
            NegotiatedGroupName = described.NegotiatedGroupName ?? OpenSslHandshakeNames.GroupName(run.Offered.NegotiatedGroup),
        };
    }

    // A session file can hold bytes that are no certificate, which only -k offers.
    private static X509Certificate2? ReadableCertificate(byte[]? der)
    {
        try
        {
            return der is null ? null : X509CertificateLoader.LoadCertificate(der);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static TlsHandshakeEvent DescribeHandshake(
        HandBuiltHandshake handshake,
        HandBuiltCertificateVerifier verifier,
        IReadOnlyList<string> offeredApplicationProtocols) => new()
        {
            ProtocolVersion = handshake.ProtocolVersion,
            CipherSuite = (TlsCipherSuite)handshake.CipherSuite,
            NegotiatedApplicationProtocol = handshake.ApplicationProtocol,
            OfferedApplicationProtocols = offeredApplicationProtocols,
            SentCertificates = verifier.PeerCertificates,
            ServerCertificate = ServerCertificateOf(verifier.PeerCertificates),
            CertificateVerified = verifier.Observed.Verified,
            CertificateVerifyResult = verifier.Observed.VerifyResult,
            PeerCertificateChain = [.. verifier.Observed.Chain.Select(der => X509CertificateLoader.LoadCertificate(der.Span))],
            PinnedPublicKeyHash = verifier.Observed.PinnedPublicKeyHash,
            NegotiatedGroupName = OpenSslHandshakeNames.GroupName(handshake.NegotiatedGroup),
            PeerSignatureTypeName = OpenSslHandshakeNames.SignatureTypeName(handshake.PeerSignatureScheme, handshake.PeerSignatureKeyAlgorithmOid),
        };

    /// <summary>
    /// The fatal <c>internal_error</c> alert OpenSSL writes when <c>--curves</c> or
    /// <c>--sigalgs</c> leaves nothing to offer, in a record with the ClientHello's legacy
    /// version 3.1 (measured 2026-10-01 with curl 8.18.0 and OpenSSL 3.5.5, BL-1087).
    /// </summary>
    internal static ReadOnlySpan<byte> InternalErrorAlertRecord => [0x15, 0x03, 0x01, 0x00, 0x02, 0x02, 0x50];

    // A --curves or --sigalgs failure sends the internal_error alert only when nothing is left
    // to offer (exit 35); a refused list (exit 59) sends nothing.
    private static byte[]? InternalErrorAlertFor(ConnectResult listFailure) =>
        listFailure.ExitCode == CurlExitCode.SslConnectError ? InternalErrorAlertRecord.ToArray() : null;

    /// <summary>
    /// The fatal <c>protocol_version</c> alert OpenSSL writes in place of a ClientHello when
    /// <c>--tls-max 1.0</c> or <c>1.1</c> leaves no version to offer, in a record of version
    /// 3.3 (measured 2026-10-02 with curl 8.18.0 and OpenSSL 3.5.5, BL-1152).
    /// </summary>
    internal static ReadOnlySpan<byte> ProtocolVersionAlertRecord => [0x15, 0x03, 0x03, 0x00, 0x02, 0x02, 0x46];

    // A failure found before the handshake: the alert when it calls for one, then the
    // plaintext is disposed whatever the write did, and cancellation escapes as in FailAsync.
    private static async ValueTask<ConnectResult> FailBeforeHandshakeAsync(IConnection plaintext, ConnectResult failure, byte[]? alertRecord, CancellationToken cancellationToken)
    {
        var thrown = alertRecord is not null ? await TrySendAlertAsync(plaintext, alertRecord, cancellationToken).ConfigureAwait(false) : null;
        await plaintext.DisposeAsync().ConfigureAwait(false);
        RethrowIfCancellation(thrown);
        return failure;
    }

    // The alert is a courtesy: a peer that is already gone leaves the failure as it was.
    private static async ValueTask<Exception?> TrySendAlertAsync(IConnection plaintext, byte[] alertRecord, CancellationToken cancellationToken)
    {
        try
        {
            await plaintext.WriteAsync(alertRecord, cancellationToken).ConfigureAwait(false);
            await plaintext.FlushAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    // Cancellation is the one exception ITlsProvider lets escape; its stack trace is kept.
    private static void RethrowIfCancellation(Exception? thrown)
    {
        if (thrown is not OperationCanceledException)
        {
            return;
        }

        ExceptionDispatchInfo.Throw(thrown);
    }

    // A handshake that failed or threw: the plaintext and the --cert certificate are
    // disposed, cancellation escapes, and anything else is the build's failure.
    private async ValueTask<ConnectResult> FailAsync(HandshakeRun run, TlsHandshakeFailure? failure, Exception? thrown)
    {
        run.Prepared.ClientCertificate?.Dispose();
        await run.Plaintext.DisposeAsync().ConfigureAwait(false);
        RethrowIfCancellation(thrown);
        var echWasOffered = run.Prepared.Settings.EchConfigs is not null;
        ReportEchRejection(run, failure, echWasOffered);
        var failed = TlsFailureEcho.Report(run.Events, _matchesSchannelBuild, thrown is null
            ? FailedHandshake(failure!, echWasOffered)
            : ConnectResult.Failed(CurlExitCode.SslConnectError, SslConnectError(thrown)));
        ReportHandshakeEndedByCloseNotify(run, failure);
        return failed;
    }

    // curl's OpenSSL build names the server and SSL_connect's own error after its failure text when a close_notify ended the
    // handshake (measured with curl 8.24.0, STD-497, ADR-1997).
    private void ReportHandshakeEndedByCloseNotify(HandshakeRun run, TlsHandshakeFailure? failure)
    {
        if (!_matchesSchannelBuild && failure is { Origin: TlsHandshakeFailureOrigin.AlertReceived, Alert: TlsAlertDescription.CloseNotify })
        {
            run.Events.ReportInfo(TlsFailureMessages.OpenSslHandshakeEndedByCloseNotify(run.TargetHost, run.Port));
        }
    }

    // A rejected ECH offer: curl traces the server's retry_configs before its failf, or
    // says there were none (measured with OpenSSL 4.0.0, ADR-0359, BL-1171). With no ECH
    // offer there is nothing rejected to trace: the alert is any other fatal alert (BL-6538).
    private static void ReportEchRejection(HandshakeRun run, TlsHandshakeFailure? failure, bool echWasOffered)
    {
        if (failure?.Alert != TlsAlertDescription.EchRequired || !echWasOffered)
        {
            return;
        }

        foreach (var line in EchRetryConfigsText.Rejected(failure.EchRetryConfigs, run.TargetHost, run.Prepared.Settings.EchConfigs!.SupportedConfig!.PublicName))
        {
            run.Events.ReportInfo(line);
        }
    }

    // Everything the handshake needs before a byte is sent, in the order the SslStream
    // provider does it: the suites, the --cert certificate, the trust event, the anchors.
    // --curves or --sigalgs leaving nothing to offer (exit 35, not a refused list's 59) is
    // the one failure OpenSSL announces with an internal_error alert (BL-1087).
    private (PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord) Prepare(
        ServerCertificateVerification verification,
        ITransferEvents events,
        HandBuiltHandshakeMessageTrace? messageTrace,
        string targetHost,
        IReadOnlyList<string> offeredApplicationProtocols,
        EndPoint? remoteEndPoint,
        bool isProxy) =>
        OpenSslEngineLoad.Failure(_options.Engine, _matchesSchannelBuild) is var (engineExitCode, engineMessage)
            ? (null, ConnectResult.Failed(engineExitCode, engineMessage), null)
            : PrepareWithLists(verification, events, messageTrace, targetHost, offeredApplicationProtocols, remoteEndPoint, isProxy);

    // What Prepare does once no --engine stands in the way: the cipher and curve lists, the --cert files and the trust.
    private (PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord) PrepareWithLists(
        ServerCertificateVerification verification,
        ITransferEvents events,
        HandBuiltHandshakeMessageTrace? messageTrace,
        string targetHost,
        IReadOnlyList<string> offeredApplicationProtocols,
        EndPoint? remoteEndPoint,
        bool isProxy)
    {
        var (suites, cipherFailure) = SelectCipherSuites();
        if (cipherFailure is not null)
        {
            return FailedBeforeHello(cipherFailure, events, messageTrace, targetHost);
        }

        var (profile, listFailure) = CurvesAndSignatureAlgorithms.Apply(Profile, _options, _matchesSchannelBuild, OpenSslSecurityLevel.Of(_options), OpenSslSuiteB.Of(_options));
        if (listFailure is not null)
        {
            return FailedBeforeHello(listFailure, events, messageTrace, targetHost);
        }

        var (signable, signatureFailure) = WithoutSuitesSigalgsLeaveUnsignable(suites, profile!);
        if (signatureFailure is not null)
        {
            return FailedBeforeHello(signatureFailure, events, messageTrace, targetHost);
        }

        var (clientCertificate, clientCertificateFailure) = LoadClientCertificate();
        if (clientCertificateFailure is not null)
        {
            SslStreamTlsProvider.ReportTrustBeforeClientCertificateFailure(events, DescribeTrust(targetHost), _matchesSchannelBuild);
            return (null, clientCertificateFailure, null);
        }

        ReportTrust(events, messageTrace, DescribeTrust(targetHost) with { ReusesCredentialHandle = ReusesCredentialHandle(targetHost, remoteEndPoint, isProxy) });
        return PrepareTrust(verification, targetHost, offeredApplicationProtocols, signable, profile!, clientCertificate!, sendsHelloBeforeTrustAnchors: messageTrace is not null);
    }

    // curl keeps no credential handle under --no-sessionid; the OpenSSL build has none.
    private bool ReusesCredentialHandle(string targetHost, EndPoint? remoteEndPoint, bool isProxy) =>
        _matchesSchannelBuild && !_options.NoSessionId && _credentialHandlePeers.HoldsOrAdds(targetHost, remoteEndPoint, isProxy);

    private bool SharesUnlistedGroups => !_matchesSchannelBuild && OpenSslSuiteB.Of(_options) is not null;

    private bool NarrowsSuitesBySignatureAlgorithms =>
        !_matchesSchannelBuild && (_options.SignatureAlgorithms ?? _options.SystemPolicy.SignatureAlgorithms) is not null;

    // --sigalgs, or the system's openssl.cnf list, takes out the TLS 1.2 suites none of its schemes can sign for (BL-7230);
    // with nothing left to run that is OpenSSL's local refusal. Without a list the suites stay as they are.
    private (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) WithoutSuitesSigalgsLeaveUnsignable(IReadOnlyList<ushort>? suites, ClientHelloProfile profile)
    {
        if (!NarrowsSuitesBySignatureAlgorithms)
        {
            return (suites, null);
        }

        var signable = CurvesAndSignatureAlgorithms.WithoutUnsignableSuites(suites ?? profile.CipherSuites, ClientHelloProfileMapping.Tls12SignatureAlgorithms(profile));
        return OffersTls13 || HoldsTls12Suite(signable)
            ? (signable, null)
            : (null, ConnectResult.Failed(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslNoCiphersAvailable));
    }

    private static bool HoldsTls12Suite(ushort[] suites)
    {
        foreach (var suite in suites)
        {
            if (IsTls12Suite(suite))
            {
                return true;
            }
        }

        return false;
    }

    // A suite, group or scheme list that leaves nothing to offer: in the OpenSSL build an exit 35 one fails inside
    // SSL_connect, which sends the internal_error alert and still traces the trust anchors after it (STD-434,
    // BL-6691); any other, and every Schannel one, fails before the trust and sends nothing.
    private (PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord) FailedBeforeHello(
        ConnectResult failure,
        ITransferEvents events,
        HandBuiltHandshakeMessageTrace? messageTrace,
        string targetHost)
    {
        var alertRecord = _matchesSchannelBuild ? null : InternalErrorAlertFor(failure);
        if (alertRecord is not null)
        {
            ReportTrust(events, messageTrace, DescribeTrust(targetHost));
        }

        SslStreamTlsProvider.ReportTrustBeforeCipherListFailure(events, DescribeTrust(targetHost), _matchesSchannelBuild);

        return (null, failure, alertRecord);
    }

    // The OpenSSL build writes its trust lines after the ClientHello the message trace reports (STD-401),
    // so a traced handshake holds the event for it; the Schannel build writes them at once.
    private static void ReportTrust(ITransferEvents events, HandBuiltHandshakeMessageTrace? messageTrace, TlsTrustEvent trust)
    {
        if (messageTrace is null)
        {
            events.ReportTlsTrust(trust);
            return;
        }

        messageTrace.HoldTrust(trust);
    }

    // The Schannel build's --ssl-auto-client-cert keeps every qualifying certificate of the store and
    // chooses at the server's CertificateRequest, by the authorities it names, as Schannel does
    // (BL-6614); every other build and option loads the one certificate --cert names, or none.
    private (LoadedClientCertificate? Loaded, ConnectResult? Failure) LoadClientCertificate()
    {
        if (_matchesSchannelBuild && _options is { AutoClientCertificate: true, ClientCertificate: null, ClientCertificateBlob: null })
        {
            var choice = new AutomaticClientCertificateChoice(AutomaticClientCertificate.ChooseAll(_certificateStore, _timeProvider.GetUtcNow()));
            return (new LoadedClientCertificate(choice, null, choice.ChooseFor), null);
        }

        var (certificate, failure) = ClientCertificateLoader.Load(_options, _matchesSchannelBuild, _certificateStore, _timeProvider.GetUtcNow());
        return (new LoadedClientCertificate(certificate, PresentedBy(certificate), null), failure);
    }

    // The Schannel build sends no certificate whose key a legacy CSP holds (STD-447); every other build and key sends it.
    internal TlsClientCertificate? PresentedBy(X509Certificate2? certificate) =>
        _matchesSchannelBuild && KeyIsHeldByLegacyCsp(certificate) ? null : ToTlsClientCertificate(certificate);

    /// <summary>Gets how the provider tells a key a legacy CSP holds, which tests replace.</summary>
    internal Func<X509Certificate2?, bool> KeyIsHeldByLegacyCsp { get; init; } = LegacyCspClientCertificateKey.KeyIsHeldByLegacyCsp;

    // The OpenSSL build's refusal of a legacy ceiling (BL-1152), then the trust anchors; a
    // failure disposes the client certificates.
    private (PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord) PrepareTrust(
        ServerCertificateVerification verification,
        string targetHost,
        IReadOnlyList<string> offeredApplicationProtocols,
        IReadOnlyList<ushort>? suites,
        ClientHelloProfile profile,
        LoadedClientCertificate clientCertificate,
        bool sendsHelloBeforeTrustAnchors)
    {
        if (RefusesItsVersionRange)
        {
            clientCertificate.Owned?.Dispose();
            return (null, ConnectResult.Failed(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslNoProtocolsAvailable), ProtocolVersionAlertRecord.ToArray());
        }

        var settings = ClientSettings.Of(targetHost, offeredApplicationProtocols, suites, clientCertificate.Presented, profile) with
        {
            ClientCertificateChooser = clientCertificate.Chooser,
            RequestOcspStatus = _options.RequireCertificateStatus,
            MatchesOpenSslBuild = !_matchesSchannelBuild,
            MayShareUnlistedGroups = SharesUnlistedGroups,
            HoldsCurvesToSuiteB = SharesUnlistedGroups,
            TimeProvider = _timeProvider,
            KeyLog = _options.KeyLogFile is { } keyLogFile ? new NssKeyLogFile(keyLogFile) : null,
            MinimumDhPrimeBits = OfferedSecurityLevel.MinimumDhPrimeBits(_matchesSchannelBuild ? 0 : OpenSslSecurityLevel.Of(_options)),
            MinimumRsaKeyExchangeBits = _windowsOffer.MinimumRsaKeyExchangeBits,
        };
        try
        {
            var (chainPolicy, anchorsBesideSystemStore, revocationLists) = verification.ReadTrustAnchors();
            return (new PreparedHandshake(
                settings with { ClientCertificate = verification.WithIssuer(settings.ClientCertificate, chainPolicy, anchorsBesideSystemStore, OpenSslSecurityLevel.Of(_options)) },
                clientCertificate.Owned,
                new HandBuiltCertificateVerifier(verification, chainPolicy, anchorsBesideSystemStore, revocationLists, targetHost, UntrustedStapleClock) { DefersRejectionUntilHandshakeEnds = verification.JudgesCertificateAfterHandshake || !_matchesSchannelBuild, DefersStapleRefusal = !_matchesSchannelBuild, RefusesBrokenDigestSignatures = _matchesSchannelBuild }), null, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return WithoutTrustAnchors(verification, exception, targetHost, settings, clientCertificate, sendsHelloBeforeTrustAnchors);
        }
    }


    // Trust anchors that could not be loaded: curl's OpenSSL build loads them only once its ClientHello is out, so its
    // handshake is prepared to send the hello and carries the failure (STD-451, BL-6710); any other fails here.
    private static (PreparedHandshake? Prepared, ConnectResult? Failure, byte[]? AlertRecord) WithoutTrustAnchors(
        ServerCertificateVerification verification,
        Exception exception,
        string targetHost,
        ClientSettings settings,
        LoadedClientCertificate clientCertificate,
        bool sendsHelloBeforeTrustAnchors)
    {
        var (exitCode, message) = verification.TrustAnchorsUnusable(exception);
        var failure = ConnectResult.Failed(exitCode, message);
        if (sendsHelloBeforeTrustAnchors)
        {
            return (new PreparedHandshake(settings, clientCertificate.Owned, new HandBuiltCertificateVerifier(verification, null, [], null, targetHost)) { TrustAnchorFailure = failure }, null, null);
        }

        clientCertificate.Owned?.Dispose();
        return (null, failure, null);
    }

    // Under -k the OpenSSL build trusts no OCSP responder, every build's --cert-status
    // check being the OpenSSL build's (ADR-0191, ADR-0862).
    private TimeProvider? UntrustedStapleClock =>
        _options.Insecure && _options.RequireCertificateStatus ? _timeProvider : null;

    // The handshake's outcome, or what it threw: the transport's failures and cancellation; a traced handshake's
    // transport tells the trace of each record header.
    private async Task<(HandBuiltHandshake? Handshake, Exception? Thrown)> TryHandshakeAsync(
        IConnection plaintext,
        PreparedHandshake prepared,
        HandBuiltHandshakeMessageTrace? messageTrace,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        var transport = messageTrace?.TransportOver(plaintext) ?? new ConnectionStream(plaintext) { HoldsWritesUntilFlushed = true, PostsReadBeforeFlush = _matchesSchannelBuild };
        try
        {
            var handshake = await HandshakeAsync(transport, prepared.Settings, prepared.Verifier, earlyData, cancellationToken).ConfigureAwait(false);
            transport.PostsReadBeforeFlush = false;
            ReadAheadUnderInsecure(transport, plaintext.IsSecure, handshake);
            return (WithDeferredRejection(prepared.Verifier, handshake) with { Transport = transport }, null);
        }
        catch (Exception exception)
        {
            return (null, HandshakeWriteFailedException.Of(exception, transport));
        }
    }

    // Under -k curl's Schannel build is reading by the time a TLS 1.3 server that refuses the client certificate sends its
    // alert and resets the socket, as SslStreamTlsProvider.ReadAheadUnderInsecure says. After TLS 1.2 it reads so early only
    // once a certificate was asked for, as that method does: without a read waiting, the reset also discards a response the
    // server sent before it, such as a 413 to an upload (measured with curl 8.24.0, BL-7638).
    private void ReadAheadUnderInsecure(ConnectionStream transport, bool insideTlsTunnel, HandBuiltHandshake handshake)
    {
        if (_matchesSchannelBuild && _options.Insecure && !insideTlsTunnel && IsCompletedAndMayBeRefused(handshake))
        {
            transport.StartReadAhead();
        }
    }

    private static bool IsTls13(HandBuiltHandshake handshake) => handshake.ProtocolVersion == SslProtocols.Tls13;

    private static bool IsCompletedAndMayBeRefused(HandBuiltHandshake handshake) =>
        Completed(handshake) && (IsTls13(handshake) || IsTls12CertificateRequested(handshake));

    private static bool IsTls12CertificateRequested(HandBuiltHandshake handshake) =>
        handshake.Stream is Tls12ClientStream { Handshake.ClientCertificateRequested: true };

    // With --cacert curl's Schannel build validates the server certificate once the handshake is
    // over, so the verifier held its rejection back; a handshake that completed is then refused with it (STD-250, BL-6385).
    // The stapled status every build judges here, from the chain that verified, which holds an issuer the server did not send (ADR-1822).
    // curl's OpenSSL build judges the host name, the pin and the stapled status only after SSL_connect, so it holds
    // those refusals back, the staple's included, and keeps what the completed handshake negotiated (STD-401, BL-6710);
    // a chain that fails verification it refuses inside the handshake (STD-471, BL-6880, ADR-1661).
    // The pin comes last, after the stapled status (ADR-1795).
    private HandBuiltHandshake WithDeferredRejection(HandBuiltCertificateVerifier verifier, HandBuiltHandshake handshake)
    {
        if (handshake.Failure is not null)
        {
            return handshake;
        }

        var judged = handshake.CertificateStatus is null || RefusedBeforeStatus(verifier)
            ? handshake
            : WithCertificateStatus(handshake, StapledCertificateStatus.Check(verifier, _options.Insecure, _timeProvider.GetUtcNow()));
        return judged.Failure is null && verifier.DeferredRejection is { } rejected
            ? RefusedAfterHandshake(judged, new TlsHandshakeFailure(TlsAlertDescription.BadCertificate, rejected))
            : judged;
    }

    private static bool RefusedBeforeStatus(HandBuiltCertificateVerifier verifier) =>
        verifier.DeferredRejection is not null && !verifier.Observed.PinnedPublicKeyRefused;

    private HandBuiltHandshake WithCertificateStatus(HandBuiltHandshake handshake, OcspStapleOutcome status) =>
        status.IsGood
            ? handshake with { CertificateStatus = status }
            : RefusedAfterHandshake(handshake, new TlsHandshakeFailure(TlsAlertDescription.BadCertificateStatusResponse, null) { CertificateStatusRejection = status });

    private HandBuiltHandshake RefusedAfterHandshake(HandBuiltHandshake handshake, TlsHandshakeFailure failure) =>
        _matchesSchannelBuild ? HandBuiltHandshake.Failed(failure) : handshake with { Failure = failure };

    // A certificate the verifier rejected fails as the SslStream provider fails it, a stapled
    // OCSP response --cert-status rejected is exit 91 (ADR-0191), a server that did not accept
    // the ECH offer is exit 101 (ADR-0327; an ech_required alert with no offer is any other
    // alert, BL-6538), and any other handshake failure is exit 35.
    private ConnectResult FailedHandshake(TlsHandshakeFailure failure, bool echWasOffered) =>
        failure.Alert == TlsAlertDescription.EchRequired && echWasOffered
            ? ConnectResult.Failed(CurlExitCode.EchRequired, TlsFailureMessages.EchRequired)
            : failure.CertificateRejection is ValueTuple<CurlExitCode, string> rejected
            ? ConnectResult.Failed(rejected.Item1, rejected.Item2)
            : failure.CertificateStatusRejection is { } statusRejection
            ? ConnectResult.Failed(CurlExitCode.SslInvalidCertStatus, CertificateStatusFailureMessages.For(statusRejection))
            : ConnectResult.Failed(HandshakeFailureExitCode(failure), HandshakeFailureMessage(failure));

    private async Task<HandBuiltHandshake> HandshakeAsync(
        Stream transport,
        ClientSettings settings,
        IServerCertificateVerifier verifier,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        // Every TLS 1.3 suite is runnable (BL-811), and a --tls13-ciphers list naming none
        // is exit 59 before this, so a range reaching TLS 1.3 always offers it. An ECH offer
        // raises the minimum to TLS 1.3, as curl's OpenSSL build does (ADR-0359, BL-1950).
        var runsTls13 = OffersTls13;
        var runsTls12 = OffersBelowTls13 && settings.EchConfigs is null && settings.OffersSuiteFor(IsTls12Suite);
        return runsTls13 && runsTls12 ? await HandshakeTls13OrTls12Async(transport, settings, verifier, earlyData, cancellationToken).ConfigureAwait(false)
            : runsTls13 ? await HandshakeTls13Async(transport, settings, verifier, earlyData, cancellationToken).ConfigureAwait(false)
            : await HandshakeTls12Async(transport, settings, verifier, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsTls12Suite(ushort cipherSuite) => Tls12CipherSuite.Find(cipherSuite) is not null;

    private static HandBuiltHandshake Describe(TlsConnectResult result) =>
        result.Tls13Stream is { } tls13Stream ? HandBuiltHandshake.Completed(tls13Stream)
            : result.Tls12Stream is { } tls12Stream ? HandBuiltHandshake.Completed(tls12Stream)
            : HandBuiltHandshake.Failed(result.Failure!);

    // One ClientHello offering both, continued on the version the ServerHello picks (BL-821).
    private async Task<HandBuiltHandshake> HandshakeTls13OrTls12Async(
        Stream transport,
        ClientSettings settings,
        IServerCertificateVerifier verifier,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        var offer = new TlsClientSettings(settings.ToTls13(alongsideTls12: true), settings.ToTls12(_options));
        return Describe(await TlsClientConnection.ConnectWithEarlyDataAsync(transport, offer, _random, verifier, earlyData, cancellationToken).ConfigureAwait(false));
    }

    private async Task<HandBuiltHandshake> HandshakeTls13Async(
        Stream transport,
        ClientSettings settings,
        IServerCertificateVerifier verifier,
        ReadOnlyMemory<byte> earlyData,
        CancellationToken cancellationToken)
    {
        var tls13 = await Tls13ClientConnection.ConnectWithEarlyDataAsync(transport, settings.ToTls13(alongsideTls12: false), _random, verifier, earlyData, cancellationToken).ConfigureAwait(false);
        return tls13.Stream is { } tls13Stream ? HandBuiltHandshake.Completed(tls13Stream) : HandBuiltHandshake.Failed(tls13.Failure!);
    }

    private async Task<HandBuiltHandshake> HandshakeTls12Async(
        Stream transport,
        ClientSettings settings,
        IServerCertificateVerifier verifier,
        CancellationToken cancellationToken)
    {
        var tls12 = await Tls12ClientConnection.ConnectAsync(transport, settings.ToTls12(_options), _random, verifier, cancellationToken).ConfigureAwait(false);
        return tls12.Stream is { } tls12Stream ? HandBuiltHandshake.Completed(tls12Stream) : HandBuiltHandshake.Failed(tls12.Failure!);
    }

    // ADR-0011 and ADR-0896 as SslStreamTlsProvider applies them: the Schannel build reads
    // --ciphers as ALG_IDs and ignores --tls13-ciphers; the OpenSSL build offers what they
    // name that the client can run, and a list naming none of those is exit 59.
    private (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) SelectCipherSuites() =>
        _matchesSchannelBuild ? SelectSchannelCipherSuites() : SelectOpenSslCipherSuites();

    // A list curl itself refuses comes first, before it asks Schannel for a credential.
    private (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) SelectSchannelCipherSuites() =>
        SchannelAlgorithmList.Refusal(_options.Ciphers, _options.MinimumVersion) is null && _windowsOffer.Failure is { } nothingLeft
            ? (null, nothingLeft)
            : SchannelAlgorithmList.OfferedSuites(_options.Ciphers, Profile.CipherSuites, _options.MinimumVersion);

    private (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) SelectOpenSslCipherSuites()
    {
        var (suites, failureMessage) = OpenSslCipherSuites.Select(_options.Ciphers, _options.Tls13Ciphers, _options.SystemPolicy);
        if (suites is null)
        {
            return (null, failureMessage is null ? null : ConnectResult.Failed(CurlExitCode.SslCipher, failureMessage));
        }

        // A list naming only suites the client cannot run, as PSK ones, is a list to OpenSSL too: its local refusal, not exit 59.
        return WithoutSuitesOpenSslRefusesLocally([.. suites.Select(suite => (ushort)suite).Where(CanOffer)]);
    }

    /// <summary>
    /// Keeps of <paramref name="offered" /> what OpenSSL itself would offer: no suite below the
    /// security level (BL-7075, ADR-1783), and
    /// nothing at all when the range reaches TLS 1.3 and no TLS 1.3 suite is left, or when no suite is, which OpenSSL
    /// refuses with <c>no ciphers available</c> and an <c>internal_error</c> alert before any
    /// ClientHello (measured with curl 8.18.0 and OpenSSL 3.5.5, STD-434, BL-6691).
    /// </summary>
    /// <param name="offered">The suites the cipher options name that the client can run.</param>
    /// <returns>The suites to offer, or the exit 35 failure.</returns>
    internal (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) WithoutSuitesOpenSslRefusesLocally(ushort[] offered)
    {
        var securityLevel = OpenSslSecurityLevel.Of(_options);
        ushort[] kept = [.. offered.Where(suite => OfferedSecurityLevel.OfSuite(suite) >= securityLevel)];
        var runs = OffersTls13 ? kept.Any(Tls13RecordProtection.CanProtect) : kept.Length > 0;
        return !runs
            ? (null, ConnectResult.Failed(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslNoCiphersAvailable))
            : (kept, null);
    }

    // Whether a client the range runs can protect records with the suite.
    private bool CanOffer(ushort cipherSuite) =>
        (OffersTls13 && Tls13RecordProtection.CanProtect(cipherSuite)) || (OffersBelowTls13 && IsTls12Suite(cipherSuite));

    private string SslConnectError(Exception failure) => _matchesSchannelBuild
        ? TlsFailureMessages.SchannelSslConnectError(failure, OffersOnlyVersionsBelowTls12)
        : TlsFailureMessages.OpenSslSslConnectError(failure);

    // The Schannel build ignores --sigalgs and --curves (ADR-0874), so its failed handshake
    // prints Schannel's text whether or not either is given.
    private string HandshakeFailureMessage(TlsHandshakeFailure failure) =>
        _matchesSchannelBuild ? TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, _options.MinimumVersion, _options.MaximumVersion)
        : TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure);

    // Exit 35, except that the Schannel build reads a server's unknown_ca alert as SEC_E_UNTRUSTED_ROOT, exit 60 (STD-331),
    // and the OpenSSL build reads a server's certificate_expired alert as a failed verification, exit 60 (BL-6971), and its
    // certificate_required alert as a client-certificate problem, exit 98 (STD-526).
    private CurlExitCode HandshakeFailureExitCode(TlsHandshakeFailure failure) =>
        _matchesSchannelBuild ? TlsFailureMessages.SchannelHandBuiltHandshakeExitCode(failure, _options.MinimumVersion, _options.MaximumVersion)
        : TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode(failure);

    // What a handshake was prepared with: the ClientHello's settings, the client certificates
    // the connection disposes, and the verifier that judges the server's chain.
    private sealed record PreparedHandshake(
        ClientSettings Settings,
        IDisposable? ClientCertificate,
        HandBuiltCertificateVerifier Verifier)
    {
        // The trust anchors that could not be loaded, which the OpenSSL build reports once its ClientHello is out (STD-451).
        internal ConnectResult? TrustAnchorFailure { get; init; }
    }

    // The client certificate as loaded: what is disposed with the connection, the certificate
    // presented, and, for --ssl-auto-client-cert in the Schannel build, what chooses one at the
    // server's request in its place.
    private sealed record LoadedClientCertificate(
        IDisposable? Owned,
        TlsClientCertificate? Presented,
        TlsClientCertificateChooser? Chooser);

    // What the ClientHello offers, before the TLS 1.3 or TLS 1.2 client is chosen: the
    // platform curl's profile (BL-820), its suites replaced by the cipher options' when given.
    private sealed record ClientSettings(
        string? ServerName,
        IReadOnlyList<string> ApplicationProtocols,
        IReadOnlyList<ushort>? CipherSuites,
        TlsClientCertificate? ClientCertificate,
        ClientHelloProfile Profile)
    {
        // --cert-status: ask for a stapled OCSP response and judge it on this clock.
        internal bool RequestOcspStatus { get; init; }

        // Treat alerts and empty records as OpenSSL does (ADR-1997), and over TLS 1.3 an extension or a staple the server
        // should not have sent (ADR-1895).
        internal bool MatchesOpenSslBuild { get; init; }

        // OpenSSL's Suite B mode sends the default key shares though its groups list leaves them out (BL-7460).
        internal bool MayShareUnlistedGroups { get; init; }

        // Suite B: each ECDSA suite holds the server's TLS 1.2 key and share to one curve (BL-7541).
        internal bool HoldsCurvesToSuiteB { get; init; }

        // The smallest DHE prime the security level lets a TLS 1.2 server choose (BL-7075).
        internal int MinimumDhPrimeBits { get; init; }

        // The shortest RSA key Windows' settings let a server have for an RSA key exchange (BL-7590).
        internal int MinimumRsaKeyExchangeBits { get; init; }

        // --ssl-auto-client-cert in the Schannel build: chooses the certificate at the server's request (BL-6614).
        internal TlsClientCertificateChooser? ClientCertificateChooser { get; init; }

        // --ssl-sessions: the session the TLS 1.3 ClientHello offers to resume, if any.
        internal TlsSessionRecord? ResumptionSession { get; init; }

        internal Tls12Session? Tls12ResumptionSession { get; init; }

        // --ech: the configurations the TLS 1.3 ClientHello seals its inner hello for, if any.
        internal EchConfigList? EchConfigs { get; init; }

        // --ech grease: a GREASE encrypted_client_hello in the TLS 1.3 ClientHello.
        internal bool SendEchGrease { get; init; }

        // --tls-earlydata: offer early_data on the resumed session (BL-1105).
        internal bool OfferEarlyData { get; init; }

        internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

        // SSLKEYLOGFILE: where the TLS 1.3 and TLS 1.2 handshakes log their secrets (BL-2327, BL-2339).
        internal ITlsKeyLog? KeyLog { get; init; }

        // The OpenSSL build's -v: told each handshake message the TLS 1.3 or TLS 1.2 client sees (BL-4009).
        internal TlsHandshakeMessageObserver? HandshakeMessageObserver { get; init; }

        private IReadOnlyList<ushort> OfferedSuites => CipherSuites ?? Profile.CipherSuites;

        internal static ClientSettings Of(
            string targetHost,
            IReadOnlyList<string> applicationProtocols,
            IReadOnlyList<ushort>? cipherSuites,
            TlsClientCertificate? clientCertificate,
            ClientHelloProfile profile) =>
            new(ServerNameFor(targetHost), applicationProtocols, cipherSuites, clientCertificate, profile);

        // Both builds send a 32-byte legacy session ID (middlebox compatibility mode). Beside
        // TLS 1.2, OpenSSL keeps the TLS 1.2-only groups in supported_groups (measured, BL-1086);
        // with TLS 1.3 alone, a group TLS 1.3 cannot use is not offered.
        internal Tls13ClientSettings ToTls13(bool alongsideTls12) => new()
        {
            ServerName = ServerName,
            ApplicationProtocols = ApplicationProtocols,
            ClientCertificate = ClientCertificate,
            ClientCertificateChooser = ClientCertificateChooser,
            RequestOcspStatus = RequestOcspStatus,
            DefersCertificateStatusRejection = RequestOcspStatus,
            AppliesOpenSslRecordRules = MatchesOpenSslBuild,
            RefusesUndecodableOcspResponse = MatchesOpenSslBuild,
            RecognisedExtensions = MatchesOpenSslBuild ? RecognisedTlsExtensions.OpenSsl : null,
            AcceptsCertificateRequestContextInHandshake = MatchesOpenSslBuild,
            TimeProvider = TimeProvider,
            ResumptionSession = ResumptionSession,
            OfferEarlyData = OfferEarlyData,
            CipherSuites = [.. OfferedSuites.Where(Tls13RecordProtection.CanProtect)],
            SupportedGroups = alongsideTls12 ? Profile.SupportedGroups : [.. Profile.SupportedGroups.Where(TlsNamedGroup.CanShare)],
            KeyShareGroups = Profile.KeyShareGroups,
            MayShareUnlistedGroups = MayShareUnlistedGroups,
            SignatureAlgorithms = ClientHelloProfileMapping.CheckableSignatureAlgorithms(Profile),
            CertificateCompressionAlgorithms = Profile.CertificateCompressionAlgorithms,
            ExtensionOrder = WithEncryptedClientHello(WithPadding(WithEarlyData(ClientHelloProfileMapping.ExtensionOrder(Profile, RequestOcspStatus)))),
            FixedExtensions = ClientHelloProfileMapping.FixedExtensions(Profile),
            SendLegacySessionId = true,
            EncryptedClientHelloConfigs = EchConfigs,
            SendEncryptedClientHelloGrease = SendEchGrease,
            KeyLog = KeyLog,
            HandshakeMessageObserver = HandshakeMessageObserver,
        };

        // padding follows the measured extensions and early_data, where OpenSSL sends it (BL-1048).
        private IReadOnlyList<TlsExtensionType> WithPadding(IReadOnlyList<TlsExtensionType> order) =>
            Profile.PadsTcpHello ? [.. order, TlsExtensionType.Padding] : order;

        // early_data follows the profile's measured extensions, where OpenSSL sends it (BL-1105).
        private IReadOnlyList<TlsExtensionType> WithEarlyData(IReadOnlyList<TlsExtensionType> order) =>
            OfferEarlyData ? [.. order, TlsExtensionType.EarlyData] : order;

        // encrypted_client_hello goes last, after the profile's measured extensions (ADR-0327).
        private IReadOnlyList<TlsExtensionType> WithEncryptedClientHello(IReadOnlyList<TlsExtensionType> order) =>
            EchConfigs is null && !SendEchGrease ? order : [.. order, TlsExtensionType.EncryptedClientHello];

        // Whether the suites to offer include one the predicate accepts; the profiles always do.
        internal bool OffersSuiteFor(Func<ushort, bool> canProtect) => CipherSuites?.Any(canProtect) ?? true;

        // A range that reaches TLS 1.3 offers TLS 1.2 as its ceiling below it, and with no
        // minimum starts at TLS 1.2, curl's default minimum since 8.10.0 (ADR-0205).
        internal Tls12ClientSettings ToTls12(TlsClientOptions options) => new()
        {
            SessionToResume = Tls12ResumptionSession,
            HoldsCurvesToSuiteB = HoldsCurvesToSuiteB,
            ServerName = ServerName,
            MinimumDhPrimeBits = MinimumDhPrimeBits,
            MinimumRsaKeyExchangeBits = MinimumRsaKeyExchangeBits,
            MinimumVersion = Tls12Minimum(options),
            MaximumVersion = Tls12Maximum(options),
            ClientHelloRecordVersion = Tls12RecordVersion(options),
            ApplicationProtocols = ApplicationProtocols,
            ClientCertificate = ClientCertificate,
            ClientCertificateChooser = ClientCertificateChooser,
            RequestOcspStatus = RequestOcspStatus,
            DefersCertificateStatusRejection = RequestOcspStatus,
            AppliesOpenSslRecordRules = MatchesOpenSslBuild,
            TimeProvider = TimeProvider,
            CipherSuites = [.. OfferedSuites.Where(IsTls12Suite)],
            SupportedGroups = ClientHelloProfileMapping.Tls12SupportedGroups(Profile),
            SignatureAlgorithms = ClientHelloProfileMapping.Tls12SignatureAlgorithms(Profile),
            OfferSessionTicket = ClientHelloProfileMapping.Sends(Profile, TlsExtensionType.SessionTicket),
            OfferExtendedMasterSecret = ClientHelloProfileMapping.Sends(Profile, TlsExtensionType.ExtendedMasterSecret),
            OfferEncryptThenMac = ClientHelloProfileMapping.Sends(Profile, TlsExtensionType.EncryptThenMac),
            PadHello = Profile.PadsTcpHello,
            ExtensionOrder = ClientHelloProfileMapping.Tls12ExtensionOrder(Profile, RequestOcspStatus),
            FixedExtensions = ClientHelloProfileMapping.Tls12FixedExtensions(Profile),
            InsertEmptyFragment = InsertsEmptyFragment(options),
            AcceptsServerWithoutRenegotiationInfo = options.SystemPolicy.AcceptsServerWithoutRenegotiationInfo,
            KeyLog = KeyLog,
            HandshakeMessageObserver = HandshakeMessageObserver,
        };

        // Schannel's hello below a TLS 1.3 ceiling is in a record of that ceiling; a TLS 1.2
        // hello offered beside TLS 1.3, and OpenSSL's, in a TLS 1.0 one (measured, BL-1152).
        private TlsProtocolVersion Tls12RecordVersion(TlsClientOptions options) =>
            Profile.Tls12RecordVersionIsTheCeiling && !ReachesTls13(options) ? Tls12Maximum(options) : TlsProtocolVersion.Tls10;

        private static bool ReachesTls13(TlsClientOptions options) => options.MaximumVersion is TlsVersion.SystemDefault or TlsVersion.Tls13;

        // An unset minimum is TLS 1.2, or the ceiling when it is below TLS 1.2, as
        // TlsVersionRange.DefaultMinimumUnder gives it (STD-330); Tls12Maximum is that already.
        private static TlsProtocolVersion Tls12Minimum(TlsClientOptions options) =>
            options.MinimumVersion == TlsVersion.SystemDefault
                ? Tls12Maximum(options)
                : ToTlsProtocolVersion(options.MinimumVersion);

        internal static TlsProtocolVersion Tls12Maximum(TlsClientOptions options) =>
            ReachesTls13(options) ? TlsProtocolVersion.Tls12 : ToTlsProtocolVersion(options.MaximumVersion);

        // TLS 1.0 for Tls10, and for a TLS 1.3 minimum, whose range offers no TLS 1.2 hello.
        private static TlsProtocolVersion ToTlsProtocolVersion(TlsVersion version) => version switch
        {
            TlsVersion.Tls11 => TlsProtocolVersion.Tls11,
            TlsVersion.Tls12 => TlsProtocolVersion.Tls12,
            _ => TlsProtocolVersion.Tls10,
        };
    }
}

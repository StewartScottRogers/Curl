using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Opens QUIC connections for <see cref="TcpConnector.ConnectMultiplexedAsync" /> (ADR-0144
/// section 3, ADR-0180): for each resolved address in turn it opens a UDP channel through
/// <see cref="IUdpChannelOpener" />, runs <c>Curl.Quic</c>'s handshake with the hand-built TLS
/// client over it, and returns the <see cref="QuicConnection" /> once the handshake completes.
/// The server's certificate is judged by the same <see cref="ServerCertificateVerification" />
/// the TCP providers use, as the OpenSSL build judges it whenever <c>--cacert</c> or <c>-k</c> is given, and a refusal
/// is worded as curl words it over QUIC (ADR-1781).
/// </summary>
public sealed class QuicDialer
{
    // curl_easy_strerror's text for each exit a QUIC connect can fail with, which curl's
    // "QUIC connect to" and "Failed to connect to" lines end with.
    private static readonly Dictionary<CurlExitCode, string> ExitCodeWords = new()
    {
        [CurlExitCode.CouldntConnect] = "Could not connect to server",
        [CurlExitCode.WeirdServerReply] = "Weird server reply",
        [CurlExitCode.SslConnectError] = "SSL connect error",
        [CurlExitCode.SendError] = "Failed sending data to the peer",
        [CurlExitCode.RecvError] = "Failure when receiving data from the peer",
        [CurlExitCode.OperationTimedOut] = "Timeout was reached",
        [CurlExitCode.PeerFailedVerification] = "SSL peer certificate or SSH remote key was not OK",
        [CurlExitCode.InterfaceFailed] = "Failed binding local connection end",
        [CurlExitCode.BadFunctionArgument] = "A libcurl function was given a bad argument",
        [CurlExitCode.SslCertProblem] = "Problem with the local SSL certificate",
        [CurlExitCode.SslCipher] = "Could not use specified SSL cipher",
        [CurlExitCode.SslCacertBadfile] = "Problem with the SSL CA cert (path? access rights?)",
        [CurlExitCode.SslCrlBadfile] = "Failed to load CRL file (path? access rights?, format?)",
        [CurlExitCode.SslIssuerError] = "Issuer check against peer certificate failed",
        [CurlExitCode.SslPinnedPubKeyNotMatch] = "SSL public key does not match pinned public key",
        [CurlExitCode.SslInvalidCertStatus] = "SSL server certificate status verification FAILED",
    };

    private const string HandshakeExpiredReason = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";

    // The words for an exit a QUIC connect failed with; an exit the table lacks reads as
    // curl's own fallback rather than throwing (BL-4914).
    internal static string WordsOf(CurlExitCode exitCode) =>
        ExitCodeWords.TryGetValue(exitCode, out var words) ? words : "Unknown error";

    private readonly IUdpChannelOpener _channelOpener;
    private readonly TlsClientOptions _options;
    private readonly bool _matchesSchannelBuild;
    private readonly TimeProvider _timeProvider;
    private readonly ITlsRandomSource _random;
    private readonly ServerCertificateVerification _verification;

    // Whether the Windows stores judge the certificate, as over TCP. No Schannel is in curl's QUIC path: with --cacert, with
    // --capath without --ca-native (ADR-1796) or -k, curl.se's Windows build answers as the OpenSSL build does, checking no revocation but --crlfile's (measured,
    // ADR-1781). What it does with a revoked certificate the Windows stores trust was not measured, so that is still refused.
    private readonly bool _judgesAsSchannelBuild;

    /// <summary>
    /// Creates the dialer for the curl build this platform usually runs, opening real UDP
    /// sockets bound to <paramref name="localAddress" /> and <paramref name="localPort" />.
    /// </summary>
    /// <param name="options">The TLS settings: the ones that judge the server's certificate (<c>-k</c>, <c>--cacert</c>, <c>--capath</c>), <c>--cert</c> and the cipher options.</param>
    /// <param name="timeProvider">The clock the handshake, its timeouts and the timings run on.</param>
    /// <param name="localAddress">The local address <c>--interface</c> gives, or <see langword="null" /> for any.</param>
    /// <param name="localPort">The local port <c>--local-port</c> gives, or <c>0</c> for an ephemeral one.</param>
    public QuicDialer(TlsClientOptions options, TimeProvider timeProvider, IPAddress? localAddress = null, int localPort = 0)
        : this(new UdpChannelOpener(localAddress, localPort), options, timeProvider)
    {
    }

    /// <summary>
    /// Creates the dialer for the curl build this platform usually runs over
    /// <paramref name="channelOpener" />, such as a <see cref="DatagramConnectorUdpChannelOpener" />
    /// for a run whose datagrams go through an injected connector (BL-2260).
    /// </summary>
    /// <param name="channelOpener">Opens the channel to each address.</param>
    /// <param name="options">The TLS settings: the ones that judge the server's certificate, <c>--cert</c> and the cipher options.</param>
    /// <param name="timeProvider">The clock the handshake, its timeouts and the timings run on.</param>
    public QuicDialer(IUdpChannelOpener channelOpener, TlsClientOptions options, TimeProvider timeProvider)
        : this(channelOpener, OpenSslSystemPolicy.AppliedTo(options, OperatingSystem.IsWindows()), OperatingSystem.IsWindows(), timeProvider, SystemTlsRandomSource.Instance)
    {
    }

    /// <summary>
    /// Creates the dialer for a named curl build over any channel opener, so a test runs the
    /// handshake against an in-memory server.
    /// </summary>
    /// <param name="channelOpener">Opens the channel to each address.</param>
    /// <param name="options">The TLS settings: the ones that judge the server's certificate, <c>--cert</c> and the cipher options.</param>
    /// <param name="matchesSchannelBuild"><see langword="true" /> for the Schannel build's messages and Winsock wording.</param>
    /// <param name="timeProvider">The clock the handshake, its timeouts and the timings run on.</param>
    /// <param name="random">Where connection IDs, the TLS client random and key shares come from.</param>
    internal QuicDialer(
        IUdpChannelOpener channelOpener,
        TlsClientOptions options,
        bool matchesSchannelBuild,
        TimeProvider timeProvider,
        ITlsRandomSource random)
    {
        _channelOpener = channelOpener ?? throw new ArgumentNullException(nameof(channelOpener));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _matchesSchannelBuild = matchesSchannelBuild;
        _judgesAsSchannelBuild = JudgesByTheWindowsStores;

        // curl gives a QUIC handshake no --ciphers list, so its @SECLEVEL= command does not reach one (measured
        // with curl 8.24.0 on ngtcp2, BL-6975, ADR-1684).
        _verification = new ServerCertificateVerification(options, _judgesAsSchannelBuild, timeProvider)
        {
            TrustsCaCertificateDirectoryAlone = TrustsCaCertificateDirectoryAlone,
            TrustsOwnRootsBesideTheWindowsStores = TrustsOwnRootsBesideTheWindowsStores,
            IsOverQuic = true,
            DefaultCaCertificateDirectory = DefaultCaCertificateDirectoryOf(matchesSchannelBuild),
            SecurityLevel = SecurityLevel,
        };
    }

    // The system's openssl.cnf sets one for every context, a QUIC one too (ADR-1879).
    private int SecurityLevel => _matchesSchannelBuild ? 0 : OpenSslSecurityLevel.OfSystem(_options);

    /// <summary>Gets the hashed directory trusted beside <c>--cacert</c>, or <see langword="null" /> on the Windows build, which has none (ADR-1866).</summary>
    internal string? DefaultCaCertificateDirectory => _verification.DefaultCaCertificateDirectory;

    private static string? DefaultCaCertificateDirectoryOf(bool matchesSchannelBuild) =>
        matchesSchannelBuild ? null : SslStreamTlsProvider.OpenSslDefaultCaCertificateDirectory;

    private bool JudgesByTheWindowsStores =>
        _matchesSchannelBuild && !NamesItsOwnRoots && !_options.Insecure;

    private bool NamesItsOwnRoots => _options.HasCaCertificates || TrustsCaCertificateDirectoryAlone || TrustsOwnRootsBesideTheWindowsStores;

    // --capath without --cacert or --ca-native is all curl.se's Windows build trusts over QUIC (measured with curl 8.24.0, ADR-1796).
    private bool TrustsCaCertificateDirectoryAlone =>
        _matchesSchannelBuild && _options is { CaCertificateDirectory: not null, HasCaCertificates: false, UsesNativeCaStore: false };

    // --ca-native beside --cacert or --capath adds the roots given to the Windows stores (measured with curl 8.24.0, ADR-1867), and
    // --crlfile holds a chain those stores trust to its lists though no root is given (ADR-1897).
    private bool TrustsOwnRootsBesideTheWindowsStores =>
        _matchesSchannelBuild
        && _options is { Insecure: false, CaCertificateBlob: null }
        && (GivesACaFileOrDirectory ? _options.UsesNativeCaStore : _options.CertificateRevocationListFile is not null);

    private bool GivesACaFileOrDirectory => _options.CaCertificateFile is not null || _options.CaCertificateDirectory is not null;

    /// <summary>
    /// Gets a value indicating whether a completed handshake writes the <c>[HTTP/3]</c> lines
    /// curl 8.18.0's ngtcp2 build writes under <c>-v --trace-config http/3</c> between its TLS
    /// lines and <c>Established connection</c> (BL-1208, ADR-0388): the handshake's time and the
    /// server's transport parameters, the bidirectional stream limit, <c>peer verified</c> and
    /// <c>connect -&gt; 0, done=1</c>.
    /// </summary>
    public bool WritesHttp3ConnectionLines { get; init; }

    /// <summary>
    /// Races the addresses until a QUIC handshake completes, as curl does (<see cref="QuicAddressRace" />): the
    /// next is dialled beside a silent one after <see cref="QuicDialRequest.HappyEyeballsTimeout" />, or at once when the
    /// last one running fails. A connect limit that passes ends the race; when every address fails, the last
    /// failure is the result, and only it writes curl's closing <c>Failed to connect to</c> line.
    /// </summary>
    /// <param name="request">What to dial.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The open connection with its timings, or curl's exit code and message.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled before the connect's limit; a handshake cancelled at the limit is exit 28 (ADR-1457).</exception>
    internal async ValueTask<MultiplexedConnectResult> DialAsync(QuicDialRequest request, CancellationToken cancellationToken)
    {
        request = WithoutDefaultConnectTimeout(request);
        if (RemainingOfTheConnectLimit(request) <= TimeSpan.Zero)
        {
            return TimedOutBeforeTheFirstDial(request);
        }

        var report = new QuicRaceReport(request.Addresses.Count);
        var race = new QuicAddressRace(
            request.Addresses.Count,
            request.HappyEyeballsTimeout,
            _timeProvider,
            (index, token) => AttemptWithinTheConnectLimitAsync(request with { Race = report }, new IPEndPoint(request.Addresses[index], request.Port), tunnel: null, token));
        return await race.RunAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a value indicating whether this dialer's channels go through a proxy that resolves host names
    /// (<see cref="DatagramConnectorUdpChannelOpener.ProxyResolvesHostNames" />), so a host name is dialled
    /// with <see cref="DialByNameAsync" /> and never resolved locally (EXT-150, BL-6380).
    /// </summary>
    internal bool ProxyResolvesHostNames => _channelOpener is DatagramConnectorUdpChannelOpener { ProxyResolvesHostNames: true };

    /// <summary>
    /// Opens the channel to the target by name through a proxy that resolves it (<c>--masque</c>'s CONNECT-UDP,
    /// RFC 9298) and runs the handshake over it as over any tunnel: no <c>Trying</c> line, and the target's
    /// name still the TLS server name the certificate is checked against. The connection's remote end is
    /// the unspecified address at the target's port, since only the proxy learns the target's address.
    /// </summary>
    /// <param name="request">The target, its unresolved destination and the connect's clock.</param>
    /// <param name="cancellationToken">Cancels the open and the handshake.</param>
    /// <returns>The QUIC connection, or the open's or the handshake's failure.</returns>
    internal async ValueTask<MultiplexedConnectResult> DialByNameAsync(QuicDialRequest request, CancellationToken cancellationToken)
    {
        var opened = await ((DatagramConnectorUdpChannelOpener)_channelOpener).OpenByNameAsync(request.DestinationHost, request.Port, cancellationToken).ConfigureAwait(false);
        return opened.Channel is null
            ? MultiplexedConnectResult.Failed(opened.ExitCode, opened.ErrorMessage!)
            : await DialThroughTunnelAsync(request, opened.Channel, new IPEndPoint(IPAddress.Any, request.Port), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the QUIC handshake over <paramref name="tunnel" />, a CONNECT-UDP tunnel through an
    /// HTTP proxy at <paramref name="proxyEndPoint" /> (BL-942): no <c>Trying</c> line, as
    /// curl 8.22.0 prints none once the tunnel is up (measured), and the tunnel disposed when
    /// the handshake does not connect.
    /// </summary>
    /// <param name="request">The target, its destination and the connect's clock.</param>
    /// <param name="tunnel">The datagram channel the tunnel carries.</param>
    /// <param name="proxyEndPoint">The proxy's address, which the failure lines name.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The QUIC connection, or the handshake's failure.</returns>
    internal async ValueTask<MultiplexedConnectResult> DialThroughTunnelAsync(
        QuicDialRequest request,
        IDatagramChannel tunnel,
        IPEndPoint proxyEndPoint,
        CancellationToken cancellationToken)
    {
        request = WithoutDefaultConnectTimeout(request) with { IsThroughTunnel = true };
        var result = await AttemptWithinTheConnectLimitAsync(request, proxyEndPoint, tunnel, cancellationToken).ConfigureAwait(false);
        if (result.Connection is null)
        {
            await tunnel.DisposeAsync().ConfigureAwait(false);
        }

        return result;
    }

    // One attempt in what is left of the connect's limit, or the timeout when nothing is left.
    private async ValueTask<MultiplexedConnectResult> AttemptWithinTheConnectLimitAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        IDatagramChannel? tunnel,
        CancellationToken cancellationToken)
    {
        var remaining = RemainingOfTheConnectLimit(request);
        return remaining <= TimeSpan.Zero
            ? TimedOut(request, handshakeExpiry: null)
            : await AttemptAsync(request, endPoint, HandshakeLimitWithin(request, remaining), tunnel, cancellationToken).ConfigureAwait(false);
    }

    // curl's ngtcp2 handshake timeout is --connect-timeout, else its own 10 s, never -m (curl 8.24.0, BL-7354): a -m
    // longer than that leaves the 10 s in place, which null stands for.
    private static TimeSpan? HandshakeLimitWithin(QuicDialRequest request, TimeSpan? remaining) =>
        request.IsConnectLimitMaxTime && request.GivenConnectTimeout is null && remaining.GetValueOrDefault() > QuicClientConnector.DefaultHandshakeTimeout
            ? null
            : remaining;

    private TimeSpan? RemainingOfTheConnectLimit(QuicDialRequest request) =>
        request.ConnectTimeout - _timeProvider.GetElapsedTime(request.Started);

    // A limit the resolve used up: curl still names the first address, then times out; -m gives --connect-timeout's
    // lines here (measured with curl 8.24.0, BL-7279).
    private MultiplexedConnectResult TimedOutBeforeTheFirstDial(QuicDialRequest request)
    {
        request.Target.Events.ReportInfo($"  Trying {new IPEndPoint(request.Addresses[0], request.Port)}...");
        return TimedOut(request with { IsConnectLimitMaxTime = false }, handshakeExpiry: null);
    }

    // curl's default 300 s connect timeout does not govern a QUIC handshake: ngtcp2's own 10 s
    // handshake timeout (exit 55) does, so the default counts as no --connect-timeout (BL-5659).
    // The engine hands every connector a TimeSpan, so an explicit 300 s reads the same.
    private static QuicDialRequest WithoutDefaultConnectTimeout(QuicDialRequest request) =>
        request.ConnectTimeout == TcpConnector.DefaultConnectTimeout ? request with { ConnectTimeout = null } : request;

    // One address: curl's Trying line (none through a tunnel), the ClientHello's suites and
    // --cert certificate, then the connect; the certificate is disposed once the handshake no
    // longer needs it.
    private async ValueTask<MultiplexedConnectResult> AttemptAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        TimeSpan? handshakeTimeout,
        IDatagramChannel? tunnel,
        CancellationToken cancellationToken)
    {
        if (tunnel is null)
        {
            request.Target.Events.ReportInfo($"  Trying {endPoint}...");
        }

        if (CeilingExcludesTls13)
        {
            var noVersion = new QuicHandshakeFailure(CurlExitCode.SslConnectError, "QUIC needs TLS 1.3, which the TLS version ceiling excludes.") { EndsWithFailedToConnect = true, ClosingWords = WordsOf(CurlExitCode.CouldntConnect) };
            return Failed(request, endPoint, noVersion);
        }

        var (tls, loadedCertificate, preparationFailure) = PrepareTls(request, endPoint);
        using var clientCertificate = loadedCertificate;
        return tls is null
            ? preparationFailure!
            : await ConnectAsync(request, endPoint, tls, handshakeTimeout, tunnel, cancellationToken).ConfigureAwait(false);
    }

    // The trust anchors, the channel (the tunnel when there is one) and the handshake, once
    // the ClientHello is ready.
    private async ValueTask<MultiplexedConnectResult> ConnectAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        Tls13ClientSettings tls,
        TimeSpan? handshakeTimeout,
        IDatagramChannel? tunnel,
        CancellationToken cancellationToken)
    {
        // curl.se's ngtcp2 build binds the socket before it names the trust anchors (measured, BL-1025).
        var (channel, openFailure) = await OpenChannelAsync(request, endPoint, tunnel, cancellationToken).ConfigureAwait(false);
        if (channel is null)
        {
            return openFailure!;
        }

        var (verifier, clientCertificate, unusable) = CreateVerifier(request.Target.Host, tls.ClientCertificate);
        request.Target.Events.ReportTlsTrust(DescribeTrust(request.Target.Host, unusable));
        if (verifier is null)
        {
            var trustFailure = await TrustAnchorsUnusableAsync(request, channel, tunnel, unusable!).ConfigureAwait(false);
            return Failed(request, endPoint, trustFailure);
        }

        var handshakeStarted = _timeProvider.GetTimestamp();
        var handshake = new QuicClientConnectionState(new QuicClientSettings { Tls = tls with { ClientCertificate = clientCertificate } }, _random, verifier, _timeProvider);
        var (status, failure, cancellation) = await RunHandshakeAndJudgeStatusAsync(request, endPoint, handshake, channel, verifier, handshakeTimeout, cancellationToken).ConfigureAwait(false);
        if (failure is null && cancellation is null)
        {
            return Connected(request, endPoint, handshake, channel, verifier, status, handshakeStarted);
        }

        failure = ReportAnyRefusedCertificate(request, handshake, verifier, failure);
        handshake.Dispose();
        await channel.DisposeAsync().ConfigureAwait(false);
        cancellation?.Throw();
        var result = Failed(request, endPoint, failure!);
        return result.WithPeerCertificates(CertificatesListedFor(failure!, verifier));
    }

    // The handshake, then --cert-status over what it accepted; a status refused is the failure (ADR-1795).
    private async ValueTask<(OcspStapleOutcome? Status, QuicHandshakeFailure? Failure, ExceptionDispatchInfo? Cancellation)> RunHandshakeAndJudgeStatusAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        QuicClientConnectionState handshake,
        IDatagramChannel channel,
        HandBuiltCertificateVerifier verifier,
        TimeSpan? handshakeTimeout,
        CancellationToken cancellationToken)
    {
        var (failure, cancellation) = await RunHandshakeAsync(request, endPoint, handshake, channel, handshakeTimeout, cancellationToken).ConfigureAwait(false);
        if (failure is not null || cancellation is not null)
        {
            return (null, failure, cancellation);
        }

        var status = StatusOf(verifier);
        return status is { IsGood: false }
            ? (status, await RefuseStapledStatusAsync(request, handshake, channel, verifier, status).ConfigureAwait(false), null)
            : (status, null, null);
    }

    // What %{certs} lists of a failed connect: all the server sent when the name, the pin or the stapled status was refused, which
    // curl judges once the handshake is over; none for a chain refused inside it (measured with curl 8.24.0, BL-7102, ADR-1713).
    private static IReadOnlyList<ReadOnlyMemory<byte>> CertificatesListedFor(QuicHandshakeFailure failure, HandBuiltCertificateVerifier verifier) =>
        failure.ExitCode == CurlExitCode.SslInvalidCertStatus || verifier.Observed.HostNameMismatched || verifier.Observed.PinnedPublicKeyRefused
            ? verifier.PeerCertificates
            : [];

    // What --cert-status finds in the staple of a certificate otherwise accepted, or null without the option (ADR-1795).
    private OcspStapleOutcome? StatusOf(HandBuiltCertificateVerifier verifier) =>
        _options.RequireCertificateStatus ? StapledCertificateStatus.Check(verifier, _options.Insecure, _timeProvider.GetUtcNow()) : null;

    // A staple --cert-status refuses, once the handshake is over: curl closes the connection with INTERNAL_ERROR (measured, ADR-1795).
    private async ValueTask<QuicHandshakeFailure> RefuseStapledStatusAsync(
        QuicDialRequest request,
        QuicClientConnectionState handshake,
        IDatagramChannel channel,
        HandBuiltCertificateVerifier verifier,
        OcspStapleOutcome status)
    {
        var failure = ReportRefusedStatus(request, handshake, verifier, status);
        try
        {
            foreach (var datagram in handshake.Abandon(QuicTransportErrorCode.InternalError, failure))
            {
                await channel.SendAsync(datagram, channel.ServerEndPoint, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (SocketException)
        {
            // The server is gone; the certificate is refused all the same.
        }

        return failure;
    }

    // The handshake and certificate lines, the status line where curl prints one, then the reason, which curl has none of its own
    // for when the status is unknown.
    private QuicHandshakeFailure ReportRefusedStatus(QuicDialRequest request, QuicClientConnectionState handshake, HandBuiltCertificateVerifier verifier, OcspStapleOutcome status)
    {
        var events = request.Target.Events;
        verifier.Observed.ReportVerifyResult(events, isProxy: false, _judgesAsSchannelBuild);
        StapledCertificateStatus.ReportHandshake(events, DescribeHandshake(request, handshake, verifier) with { Failed = true }, status);
        var reason = status.Status == OcspStapleStatus.Unknown ? string.Empty : CertificateStatusFailureMessages.For(status);
        return new QuicHandshakeFailure(CurlExitCode.SslInvalidCertStatus, reason) { EndsWithFailedToConnect = true };
    }

    private QuicHandshakeFailure? ReportAnyRefusedCertificate(QuicDialRequest request, QuicClientConnectionState handshake, HandBuiltCertificateVerifier verifier, QuicHandshakeFailure? failure) =>
        failure switch
        {
            { TlsFailure.IsCertificateRejection: true } => ReportRefusedCertificate(request, handshake, verifier, failure),
            { TlsFailure: not null } or { ExitCode: CurlExitCode.RecvError } => ReportUnfinishedHandshake(request, failure),
            _ => failure,
        };

    // The TLS handshake failed for another reason, or the transport parameters in it were refused, the one exit 56 a handshake ends
    // with: %{ssl_verify_result} is 1 even where the certificate was found good (measured, ADR-1895).
    private static QuicHandshakeFailure ReportUnfinishedHandshake(QuicDialRequest request, QuicHandshakeFailure failure)
    {
        request.Target.Events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, isProxy: false);
        return failure;
    }

    // A certificate the verifier refused, as curl 8.24.0 reports it over QUIC (ADR-1781): the error is always the closing "Failed to
    // connect to" line. A refused chain has no reason and no handshake lines. The name and the pinned key are judged once the
    // handshake is over, so the verbose lines describe it and give the reason. --cert-status is judged before the pin.
    private QuicHandshakeFailure ReportRefusedCertificate(QuicDialRequest request, QuicClientConnectionState handshake, HandBuiltCertificateVerifier verifier, QuicHandshakeFailure failure)
    {
        var status = verifier.Observed.PinnedPublicKeyRefused ? StatusOf(verifier) : null;
        return status is { IsGood: false }
            ? ReportRefusedStatus(request, handshake, verifier, status)
            : ReportRefusedChainNameOrPin(request, handshake, verifier, failure, status);
    }

    private QuicHandshakeFailure ReportRefusedChainNameOrPin(QuicDialRequest request, QuicClientConnectionState handshake, HandBuiltCertificateVerifier verifier, QuicHandshakeFailure failure, OcspStapleOutcome? status)
    {
        var events = request.Target.Events;
        var observed = verifier.Observed;
        if (observed.PinnedPublicKeyRefused)
        {
            observed.ReportVerifyResult(events, isProxy: false, _judgesAsSchannelBuild);
        }
        else
        {
            events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, isProxy: false);
        }

        var reason = observed.HostNameMismatched ? NameMismatchReason(request.Target.Host)
            : observed.PinnedPublicKeyRefused ? failure.Message
            : string.Empty;
        if (reason.Length != 0)
        {
            StapledCertificateStatus.ReportHandshake(events, DescribeHandshake(request, handshake, verifier) with { Failed = true, HostNameMismatched = observed.HostNameMismatched }, status);
        }

        return failure with { Message = reason, EndsWithFailedToConnect = true };
    }

    private static string NameMismatchReason(string targetHost) =>
        TlsFailureMessages.OpenSslPeerFailedVerification(SslPolicyErrors.RemoteCertificateNameMismatch, chain: null, SslStreamTlsProvider.VerifiedHostName(targetHost, insecure: false)!);

    // The failure for trust anchors or revocation lists that cannot be read; the socket opened is closed,
    // and a tunnel left to DialThroughTunnelAsync, which closes it. curl goes on to the next address (measured with 8.24.0, ADR-1796).
    private async ValueTask<QuicHandshakeFailure> TrustAnchorsUnusableAsync(QuicDialRequest request, IDatagramChannel channel, IDatagramChannel? tunnel, Exception unusable)
    {
        if (tunnel is null)
        {
            await channel.DisposeAsync().ConfigureAwait(false);
        }

        var (exitCode, message) = _verification.TrustAnchorsUnusable(unusable);
        request.Target.Events.ReportCertificateVerifyResult(OpenSslVerifyResult.Unspecified, isProxy: false);
        return new QuicHandshakeFailure(exitCode, exitCode == CurlExitCode.SslCacertBadfile ? CaCertificatesUnusableReason(message) : message) { EndsWithFailedToConnect = true };
    }

    // The Windows build names the --cacert file and the --capath directory; the OpenSSL build's message stands otherwise.
    private string CaCertificatesUnusableReason(string openSslMessage) =>
        _matchesSchannelBuild && _options is { CaCertificateBlob: null, CaCertificateFile: { } file }
            ? TlsFailureMessages.LibreSslCaCertificateFileUnusable(file, _options.CaCertificateDirectory)
            : openSslMessage;

    // What the ClientHello offers, in the order HandBuiltTlsProvider prepares it: the suites,
    // then the --cert certificate. Both QUIC builds run on the OpenSSL API (ADR-0290): curl.se's
    // LibreSSL build on Windows sends its measured hello, the OpenSSL build elsewhere its own.
    private (Tls13ClientSettings? Tls, X509Certificate2? ClientCertificate, MultiplexedConnectResult? Failure) PrepareTls(QuicDialRequest request, IPEndPoint endPoint)
    {
        var prepared = PrepareTlsSettings(request, endPoint);
        if (prepared.Tls is null || CanWriteHelloWith(prepared.Tls))
        {
            return prepared;
        }

        prepared.ClientCertificate?.Dispose();
        var unwritable = new QuicHandshakeFailure(CurlExitCode.SendError, "ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE") { EndsWithFailedToConnect = true };
        return (null, null, Failed(request, endPoint, unwritable));
    }

    // LibreSSL fails to write a hello that needs a key share on a curve it cannot make one for (BL-7330).
    private bool CanWriteHelloWith(Tls13ClientSettings tls) =>
        !_matchesSchannelBuild || tls.KeyShareGroups.All(TlsNamedGroup.CanLibreSslShare);

    private (Tls13ClientSettings? Tls, X509Certificate2? ClientCertificate, MultiplexedConnectResult? Failure) PrepareTlsSettings(QuicDialRequest request, IPEndPoint endPoint)
    {
        var targetHost = request.Target.Host;
        var (suites, cipherFailure) = SelectCipherSuites();
        if (cipherFailure is not null)
        {
            return (null, null, Failed(request, endPoint, RefusedCipherSetting(cipherFailure)));
        }

        var serverName = HandBuiltTlsProvider.ServerNameFor(targetHost);
        var profile = HelloProfileFor(serverName);
        var (groups, curvesFailure) = ApplyCurves(profile);
        if (curvesFailure is not null)
        {
            return (null, null, CurvesRefusal(request, endPoint, curvesFailure));
        }

        var (certificate, certificateFailure) = ClientCertificateLoader.LoadAsOpenSslBuild(
            _options,
            SecurityLevel,
            _matchesSchannelBuild ? ClientCertificateLibrary.LibreSsl : ClientCertificateLibrary.OpenSsl);
        if (certificateFailure is not null)
        {
            return (null, null, Failed(request, endPoint, new QuicHandshakeFailure(certificateFailure.ExitCode, certificateFailure.ErrorMessage!) { EndsWithFailedToConnect = true }));
        }


        var tls = groups! with
        {
            CipherSuites = suites ?? profile.CipherSuites,
            ClientCertificate = HandBuiltTlsProvider.ToTlsClientCertificate(certificate),
        };
        return (AskingForTheStatus(tls), certificate, null);
    }

    // --cert-status asks for the stapled OCSP response, right after supported_groups as OpenSSL sends it; LibreSSL shuffles its
    // extensions (ADR-1795). StatusOf judges the response, so the handshake lets any through but, in the OpenSSL build, one that
    // cannot be decoded. Without the option LibreSSL passes over a staple and OpenSSL refuses it (ADR-1868).
    private Tls13ClientSettings AskingForTheStatus(Tls13ClientSettings tls) => tls with
    {
        RequestOcspStatus = _options.RequireCertificateStatus,
        DefersCertificateStatusRejection = _options.RequireCertificateStatus,
        IgnoresUnrequestedOcspResponse = _matchesSchannelBuild,
        RefusesUndecodableOcspResponse = !_matchesSchannelBuild,
        RecognisedExtensions = _matchesSchannelBuild ? RecognisedTlsExtensions.LibreSsl : RecognisedTlsExtensions.OpenSsl,
        TimeProvider = _timeProvider,
        ExtensionOrder = ClientHelloProfileMapping.WithStatusRequest(tls.ExtensionOrder, _options.RequireCertificateStatus),
    };

    // A --ciphers, --tls13-ciphers or --curves value OpenSSL refuses: curl 8.23.0 reports it from the QUIC
    // connection filter, so the closing "Failed to connect to" line is the error (STD-428).
    private static QuicHandshakeFailure RefusedCipherSetting(string message) =>
        new(CurlExitCode.SslCipher, message) { EndsWithFailedToConnect = true };

    // --curves over the groups and key shares the QUIC hello offers, read as the build's TLS library reads it:
    // LibreSSL in the Windows build (ADR-1923), OpenSSL elsewhere.
    private (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurves(Tls13ClientSettings profile) =>
        _matchesSchannelBuild && _options.Curves is { } curves ? ApplyCurvesAsLibreSsl(profile, curves) : ApplyCurvesAsOpenSsl(profile);

    private static (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurvesAsLibreSsl(Tls13ClientSettings profile, string curves) =>
        LibreSslGroupList.Parse(curves) is { } offered
            ? (profile with { SupportedGroups = offered.Groups, KeyShareGroups = offered.KeyShares }, null)
            : (null, ConnectResult.Failed(CurlExitCode.SslCipher, TlsFailureMessages.CurvesListRefused(curves)));

    // The same reading the TCP path gives it (BL-6572, STD-385); without --curves the hello's own stay. QUIC always offers
    // TLS 1.3, so the TLS 1.3 failures apply. The lists of the system's openssl.cnf stand where no option does; --sigalgs
    // reaches no QUIC handshake (ADR-1879).
    private (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurvesAsOpenSsl(Tls13ClientSettings profile)
    {
        if (_options.Curves is null && _options.SystemPolicy.KeepsDefaultGroupsAndSignatureAlgorithms)
        {
            return (profile, null);
        }

        var offered = ClientHelloProfile.OpenSsl with
        {
            SupportedGroups = profile.SupportedGroups,
            KeyShareGroups = profile.KeyShareGroups,
            SignatureAlgorithms = profile.SignatureAlgorithms,
        };
        var (applied, failure) = CurvesAndSignatureAlgorithms.Apply(offered, _options with { SignatureAlgorithms = null, MaximumVersion = TlsVersion.Tls13 }, matchesSchannelBuild: false, securityLevel: 0);
        return applied is null
            ? (null, failure)
            : (profile with
            {
                SupportedGroups = applied.SupportedGroups,
                KeyShareGroups = applied.KeyShareGroups,
                SignatureAlgorithms = _options.SystemPolicy.SignatureAlgorithms is null ? profile.SignatureAlgorithms : applied.SignatureAlgorithms,
            }, null);
    }

    // QUIC carries TLS 1.3 only, so a --tls-max (or --tlsv1.0/1.1/1.2 ceiling) below it leaves no
    // version to offer: curl 8.23.0's --http3-only ends in exit 35 "SSL connect error" (BL-6572, STD-385).
    private bool CeilingExcludesTls13 => _options.MaximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11 or TlsVersion.Tls12;

    // --ciphers and --tls13-ciphers as the OpenSSL build reads them (ADR-0011), cut to the
    // TLS 1.3 suites QUIC protects packets with; a list leaving none is exit 59 with
    // HandBuiltTlsProvider's message.
    private (IReadOnlyList<ushort>? Suites, string? FailureMessage) SelectCipherSuites()
    {
        var (suites, failureMessage) = OpenSslCipherSuites.Select(_options.Ciphers, _options.Tls13Ciphers, _options.SystemPolicy);
        if (suites is null)
        {
            return (null, failureMessage);
        }

        ushort[] offered = [.. suites.Select(suite => (ushort)suite).Where(QuicPacketProtection.CanProtect)];
        return offered.Length == 0
            ? (null, OpenSslCipherSuites.Unapplied(_options.Ciphers, _options.Tls13Ciphers))
            : (offered, null);
    }

    // The verifier over the --cacert or system anchors and the --crlfile lists, and the --cert certificate with the
    // issuer those anchors list in the OpenSSL build (ADR-1735), or what reading them threw.
    private (HandBuiltCertificateVerifier? Verifier, TlsClientCertificate? ClientCertificate, Exception? Unusable) CreateVerifier(string targetHost, TlsClientCertificate? clientCertificate)
    {
        try
        {
            var (chainPolicy, anchorsBesideSystemStore, revocationLists) = _verification.ReadTrustAnchors();
            return (
                new HandBuiltCertificateVerifier(_verification, chainPolicy, anchorsBesideSystemStore, revocationLists, targetHost),
                _matchesSchannelBuild ? clientCertificate : _verification.WithIssuer(clientCertificate, chainPolicy, anchorsBesideSystemStore, SecurityLevel),
                null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return (null, null, exception);
        }
    }

    // The tunnel when there is one; else a new socket, bound as --interface and --local-port ask.
    // A local end that cannot be bound fails the attempt as the TCP path's does (BindFailed); a
    // socket that cannot be opened, as a connect that reached nothing.
    private async ValueTask<(IDatagramChannel? Channel, MultiplexedConnectResult? Failure)> OpenChannelAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        IDatagramChannel? tunnel,
        CancellationToken cancellationToken)
    {
        if (tunnel is not null)
        {
            return (tunnel, null);
        }

        if (_channelOpener is DatagramConnectorUdpChannelOpener connectorOpener)
        {
            return await OpenThroughConnectorAsync(connectorOpener, request, endPoint, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return (await OpenBoundChannelAsync(request.LocalBinding, endPoint, request.Target.Events, cancellationToken).ConfigureAwait(false), null);
        }
        catch (LocalBindException exception)
        {
            return (null, BindFailed(request, exception.Failure));
        }
        catch (SocketException exception)
        {
            var failure = new QuicHandshakeFailure(CurlExitCode.CouldntConnect, ConnectFailureReason.Describe(exception, _matchesSchannelBuild));
            return (null, Failed(request, endPoint, failure));
        }
    }

    // A connector that needs the target's address (--masque's CONNECT-IP) opens now, not on the first send,
    // so the proxy's refusal is the connector's own exit code and message (EXT-151, BL-6427).
    private static async ValueTask<(IDatagramChannel? Channel, MultiplexedConnectResult? Failure)> OpenThroughConnectorAsync(
        DatagramConnectorUdpChannelOpener connectorOpener,
        QuicDialRequest request,
        IPEndPoint endPoint,
        CancellationToken cancellationToken)
    {
        var opened = await connectorOpener.OpenByNameAsync(endPoint.Address.ToString(), endPoint.Port, cancellationToken).ConfigureAwait(false);
        return opened.Channel is null
            ? (null, MultiplexedConnectResult.Failed(opened.ExitCode, opened.ErrorMessage!))
            : (opened.Channel, null);
    }

    // Unbound without a LocalBinding; else on the address chosen for the family dialled and the
    // first free port of the --local-port range, as libcurl's bindlocal binds a QUIC socket, writing the TCP path's -v bind lines to events
    // (BL-1078): curl.se's ngtcp2 build writes the same lines for its UDP socket (measured, BL-1025).
    private async ValueTask<IDatagramChannel> OpenBoundChannelAsync(LocalBindingAddressChooser? localBinding, IPEndPoint endPoint, ITransferEvents events, CancellationToken cancellationToken)
    {
        if (localBinding is null)
        {
            return _channelOpener.Open(endPoint);
        }

        var binding = localBinding.Binding;
        if ((binding.InterfaceName ?? binding.DeviceName) is { } deviceName)
        {
            // An --interface name is bound as a device first, as LocalBindingTcpDialer binds TCP's (BL-1077).
            return await _channelOpener.OpenFromDeviceAsync(
                endPoint,
                deviceName,
                bindsAddressAfterDevice: binding.InterfaceName is null,
                token => ChooseLocalEndAsync(localBinding, endPoint.AddressFamily, events, token),
                binding.PortCount,
                events,
                cancellationToken).ConfigureAwait(false);
        }

        var localEndPoint = await ChooseLocalEndAsync(localBinding, endPoint.AddressFamily, events, cancellationToken).ConfigureAwait(false);
        return _channelOpener.OpenFrom(endPoint, localEndPoint, binding.PortCount, events);
    }

    private static async ValueTask<IPEndPoint> ChooseLocalEndAsync(LocalBindingAddressChooser localBinding, AddressFamily family, ITransferEvents events, CancellationToken cancellationToken)
    {
        var localAddress = await localBinding.ChooseAsync(family, events, cancellationToken).ConfigureAwait(false);
        return new IPEndPoint(localAddress, localBinding.Binding.FirstPort);
    }

    // A local end that could not be bound, as curl.se's ngtcp2 build ends it (measured, BL-1025):
    // no "QUIC connect to" line, only "Failed to connect to", with exit 45 and exit 43 worded as
    // the TCP path words them and a local address of the other family the usual exit 7.
    private MultiplexedConnectResult BindFailed(QuicDialRequest request, LocalBindFailure failure)
    {
        var exitCode = failure switch
        {
            LocalBindFailure.InterfaceFailed => CurlExitCode.InterfaceFailed,
            LocalBindFailure.BadArgument => CurlExitCode.BadFunctionArgument,
            _ => CurlExitCode.CouldntConnect,
        };
        var elapsedMilliseconds = (long)_timeProvider.GetElapsedTime(request.NameResolved).TotalMilliseconds;
        var message = $"{request.FailedToConnect} after {elapsedMilliseconds} ms: {WordsOf(exitCode)}";
        ReportFailedToConnectAfterTheLastAddress(request, message);
        return MultiplexedConnectResult.Failed(exitCode, message);
    }

    // The channel's socket failing is curl's recvfrom() failure, exit 56. A cancellation at the
    // connect's limit, as -m's is, is the handshake timing out (ADR-1457); any other is handed
    // back for the caller to rethrow once it has disposed the handshake and channel.
    private async ValueTask<(QuicHandshakeFailure? Failure, ExceptionDispatchInfo? Cancellation)> RunHandshakeAsync(
        QuicDialRequest request,
        IPEndPoint endPoint,
        QuicClientConnectionState handshake,
        IDatagramChannel channel,
        TimeSpan? handshakeTimeout,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await new QuicClientConnector(_timeProvider) { Progress = request.Target.QuicConnectProgress }.RunHandshakeAsync(handshake, channel, handshakeTimeout, cancellationToken).ConfigureAwait(false), null);
        }
        catch (SocketException exception)
        {
            return (request.IsThroughTunnel ? TunnelReceiveFailure(exception) : ReceiveFailure(exception, endPoint), null);
        }
        catch (IOException exception) when (request.IsThroughTunnel)
        {
            // The tunnel channel fails a receive as a SocketException, so this is the send.
            return (TunnelSendFailure(exception), null);
        }
        catch (OperationCanceledException) when (IsAtConnectLimit(request))
        {
            // Failed words this timeout itself, from the connect's start.
            return (new QuicHandshakeFailure(CurlExitCode.OperationTimedOut, string.Empty), null);
        }
        catch (OperationCanceledException exception)
        {
            return (null, ExceptionDispatchInfo.Capture(exception));
        }
    }

    // curl's vquic ingress: a refusal (ECONNREFUSED, the ICMP port unreachable on Linux and macOS) before the
    // connection is up is exit 7 "QUIC: connection to <ip> port <port> refused"; any other receive error is
    // the recvfrom() failure, exit 56 (curl 8.23.0, lib/vquic/vquic.c). Windows reports the ICMP as
    // WSAECONNRESET, which stays the recvfrom() failure. Either way the error curl prints is its closing
    // line, "Failed to connect to ... Failure when receiving data from the peer" (curl 8.24.0 for Windows, BL-6912, STD-503).
    private QuicHandshakeFailure ReceiveFailure(SocketException exception, IPEndPoint server) =>
        exception.SocketErrorCode == SocketError.ConnectionRefused
            ? new QuicHandshakeFailure(CurlExitCode.CouldntConnect, $"QUIC: connection to {server.Address} port {server.Port} refused") { EndsWithFailedToConnect = true, IsReceiveFailure = true }
            : new QuicHandshakeFailure(CurlExitCode.RecvError, $"QUIC: recvfrom() unexpectedly returned -1 (errno={exception.ErrorCode}; {SocketFailureReason(exception)})") { EndsWithFailedToConnect = true, IsReceiveFailure = true };

    // Inside a CONNECT-UDP tunnel the tunnel channel fails the receive: a tunnel closed or reset is curl's "Recv
    // failure:" line, a capsule curl does not take its words for exit 56 (curl 8.24.0, BL-7394, ADR-1986).
    private QuicHandshakeFailure TunnelReceiveFailure(SocketException exception) =>
        new(CurlExitCode.RecvError, exception.SocketErrorCode == SocketError.ConnectionReset ? $"Recv failure: {SocketFailureReason(exception)}" : WordsOf(CurlExitCode.RecvError));

    // curl's "Send failure:" line, exit 55, for a write to the tunnel that fails (curl 8.24.0, BL-7394).
    private QuicHandshakeFailure TunnelSendFailure(IOException exception) =>
        new(CurlExitCode.SendError, "Send failure: " + exception.InnerException switch
        {
            SocketException { SocketErrorCode: SocketError.ConnectionAborted } when _matchesSchannelBuild => "Connection was aborted",
            SocketException socket => SocketFailureReason(socket),
            _ => exception.Message,
        });

    private bool IsAtConnectLimit(QuicDialRequest request) =>
        request.ConnectTimeout is { } limit && TcpConnector.IsAtConnectLimit(_timeProvider.GetElapsedTime(request.Started), limit);

    // curl.se's Windows build words WSAECONNRESET "Connection was reset" here (measured, ADR-0144).
    private string SocketFailureReason(SocketException exception) =>
        _matchesSchannelBuild && exception.SocketErrorCode == SocketError.ConnectionReset
            ? "Connection was reset"
            : ConnectFailureReason.Describe(exception, _matchesSchannelBuild);

    // On Windows, without --cacert, Curl verifies against the Windows stores, which curl.se's
    // LibreSSL build names as --ca-native makes it (measured, BL-1050); its embedded bundle's
    // "CA Blob from configuration" is not printed, as Curl embeds none (ADR-0144). That build has no default CApath, and
    // --capath without --ca-native names the directory alone (ADR-1796); with it both are named (ADR-1867).
    // An unusable --cacert names no anchor; an unusable --crlfile follows the anchors, which are named.
    private TlsTrustEvent DescribeTrust(string targetHost, Exception? unusable)
    {
        var trust = SslStreamTlsProvider.DescribeTrust(_options, targetHost) with
        {
            IsQuic = true,
            CertificateRevocationListFile = unusable is null ? _options.CertificateRevocationListFile : null,
            TrustAnchorsFailedToLoad = unusable is not (null or CertificateRevocationListFileException),
        };
        return _matchesSchannelBuild
            ? trust with
            {
                CaCertificateDirectory = _options.CaCertificateDirectory,
                CaCertificateFile = _options.CaCertificateFile,
                UsesWindowsSystemStores = TrustsOwnRootsBesideTheWindowsStores || !NamesItsOwnRoots,
                UnusableCaCertificatesIgnored = _verification.IgnoredUnusableCaCertificates,
            }
            : trust;
    }

    private MultiplexedConnectResult Connected(
        QuicDialRequest request,
        IPEndPoint endPoint,
        QuicClientConnectionState handshake,
        IDatagramChannel channel,
        HandBuiltCertificateVerifier verifier,
        OcspStapleOutcome? status,
        long handshakeStarted)
    {
        var handshakeCompleted = _timeProvider.GetTimestamp();
        var events = request.Target.Events;
        verifier.Observed.ReportVerifyResult(events, isProxy: false, _judgesAsSchannelBuild);
        StapledCertificateStatus.ReportHandshake(events, DescribeHandshake(request, handshake, verifier), status);
        if (WritesHttp3ConnectionLines)
        {
            ReportHttp3ConnectionLines(events, handshake, _timeProvider.GetElapsedTime(handshakeStarted, handshakeCompleted));
        }

        events.ReportConnectionOpened(new ConnectionOpenedEvent
        {
            HostName = request.DestinationHost,
            RemoteEndPoint = endPoint,
            LocalEndPoint = channel.LocalEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, 0),
            ConnectionNumber = request.ConnectionNumber,
        });

        return MultiplexedConnectResult.Connected(
            new QuicConnection(handshake, channel, _timeProvider),
            new ConnectTimings(request.Started, request.NameResolved, handshakeCompleted, handshakeCompleted),
            verifier.PeerCertificates);
    }

    // What the handshake negotiated; a certificate refused before its CertificateVerify leaves the signature type unknown.
    private TlsHandshakeEvent DescribeHandshake(QuicDialRequest request, QuicClientConnectionState handshake, HandBuiltCertificateVerifier verifier) => new()
    {
        ProtocolVersion = SslProtocols.Tls13,
        CipherSuite = (TlsCipherSuite)handshake.Tls.CipherSuite!.Code,
        NegotiatedApplicationProtocol = handshake.Tls.ApplicationProtocol,

        // curl's ngtcp2 build prints no ALPN lines for QUIC (measured, ADR-0144).
        OfferedApplicationProtocols = [],
        ServerCertificate = HandBuiltTlsProvider.ServerCertificateOf(verifier.PeerCertificates),
        CertificateVerified = verifier.Observed.Verified,
        CertificateVerifyResult = verifier.Observed.VerifyResult,
        PeerCertificateChain = [.. verifier.Observed.Chain.Select(der => X509CertificateLoader.LoadCertificate(der.Span))],
        PinnedPublicKeyHash = verifier.Observed.PinnedPublicKeyHash,
        NegotiatedGroupName = OpenSslHandshakeNames.GroupName(handshake.Tls.NegotiatedGroup),
        PeerSignatureTypeName = OpenSslHandshakeNames.SignatureTypeName(handshake.Tls.PeerSignatureScheme, handshake.Tls.PeerSignatureKeyAlgorithmOid),
        VerifiedHostName = SslStreamTlsProvider.VerifiedHostName(request.Target.Host, _options.Insecure),
        IsQuic = true,
    };

    // curl 8.18.0's ngtcp2 build's --trace-config http/3 lines once its handshake completes, as
    // measured against cloudflare-quic.com (BL-1208 Notes); its I/O loop lines between them are not written.
    private static void ReportHttp3ConnectionLines(ITransferEvents events, QuicClientConnectionState handshake, TimeSpan handshakeTime)
    {
        var server = handshake.ServerTransportParameters!;
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"[HTTP/3] handshake complete after {(long)handshakeTime.TotalMilliseconds}ms, remote transport[max_udp_payload={server.MaxUdpPayloadSize}, initial_max_data={server.InitialMaxData}]"));
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"[HTTP/3] max bidi streams now {handshake.Streams.ClientBidirectionalStreamLimit}, used 0"));
        events.ReportInfo("[HTTP/3] peer verified");
        events.ReportInfo("[HTTP/3] connect -> 0, done=1");
    }

    // The ClientHello profile of the QUIC build being matched: LibreSSL's on Windows, OpenSSL's elsewhere.
    private Tls13ClientSettings HelloProfileFor(string? serverName) =>
        _matchesSchannelBuild ? QuicClientSettings.CreateLibreSslTlsSettings(serverName) : QuicClientSettings.CreateOpenSslTlsSettings(serverName);

    // A --curves refusal: exit 59 is a cipher setting curl fails as a connect, any other exit stands as it is.
    private MultiplexedConnectResult CurvesRefusal(QuicDialRequest request, IPEndPoint endPoint, ConnectResult curvesFailure) =>
        curvesFailure.ExitCode == CurlExitCode.SslCipher
            ? Failed(request, endPoint, RefusedCipherSetting(curvesFailure.ErrorMessage!))
            : MultiplexedConnectResult.Failed(curvesFailure.ExitCode, curvesFailure.ErrorMessage!);

    private MultiplexedConnectResult Failed(QuicDialRequest request, IPEndPoint endPoint, QuicHandshakeFailure failure) =>
        request.IsThroughTunnel ? FailedInTunnel(request, failure) : FailedDialled(request, endPoint, failure);

    // Inside a CONNECT-UDP tunnel curl writes no "QUIC connect to" or "Failed to connect to" line: the failure's own words
    // are the error, and the exit code's where it has none. Only -m times the handshake out with exit 28; its own limit,
    // --connect-timeout's too, is ngtcp2's handshake expiry, exit 55 (curl 8.24.0, BL-7394, ADR-1986).
    private MultiplexedConnectResult FailedInTunnel(QuicDialRequest request, QuicHandshakeFailure failure)
    {
        if (failure.ExitCode == CurlExitCode.OperationTimedOut)
        {
            if (request.IsConnectLimitMaxTime)
            {
                return TimedOut(request, handshakeExpiry: null);
            }

            failure = new QuicHandshakeFailure(CurlExitCode.SendError, HandshakeExpiredReason);
        }

        if (failure.Message.Length == 0)
        {
            return MultiplexedConnectResult.Failed(failure.ExitCode, WordsOf(failure.ExitCode));
        }

        request.Target.Events.ReportInfo(failure.Message);
        return MultiplexedConnectResult.Failed(failure.ExitCode, failure.Message);
    }

    // curl's lines for a failed QUIC connect to an address (measured, ADR-0144): the failure, "QUIC connect
    // to" unless it was the handshake timeout, and "Failed to connect to".
    private MultiplexedConnectResult FailedDialled(QuicDialRequest request, IPEndPoint endPoint, QuicHandshakeFailure failure)
    {
        if (failure.ExitCode == CurlExitCode.OperationTimedOut)
        {
            return TimedOut(request, HandshakeExpiredReason);
        }

        var words = failure.ClosingWords ?? WordsOf(failure.ExitCode);
        var events = request.Target.Events;
        ReportFailedAttempt(events, endPoint, failure, words);

        if (_timeProvider.GetElapsedTime(request.Started) >= request.ConnectTimeout)
        {
            return request.Race.TimeOutOnce(() => FailedAfterTheConnectLimit(request, failure));
        }

        var elapsedMilliseconds = (long)_timeProvider.GetElapsedTime(request.NameResolved).TotalMilliseconds;
        var failedToConnect = $"{request.FailedToConnect} after {elapsedMilliseconds} ms: {words}";
        ReportFailedToConnectAfterTheLastAddress(request, failedToConnect);
        return MultiplexedConnectResult.Failed(failure.ExitCode, IsWordedByFailedToConnect(failure) ? failedToConnect : failure.Message);
    }

    // ngtcp2's own handshake timeout, exit 55, is worded by the closing line too (measured with curl 8.24.0, BL-7278).
    private static bool IsWordedByFailedToConnect(QuicHandshakeFailure failure) =>
        failure.EndsWithFailedToConnect || failure.ExitCode == CurlExitCode.SendError;

    // curl closes a connect with this line once, when no address is left to try (measured with 8.24.0, BL-7283).
    private static void ReportFailedToConnectAfterTheLastAddress(QuicDialRequest request, string failedToConnect)
    {
        if (request.Race.CountFailure())
        {
            request.Target.Events.ReportInfo(failedToConnect);
        }
    }

    // The attempt's own lines: its reason, where curl gives one, then "QUIC connect to" unless it was the handshake timeout.
    private static void ReportFailedAttempt(ITransferEvents events, IPEndPoint endPoint, QuicHandshakeFailure failure, string words)
    {
        if (failure.Message.Length != 0)
        {
            events.ReportInfo(failure.Message);
        }

        if (failure.ExitCode != CurlExitCode.SendError || failure.EndsWithFailedToConnect)
        {
            events.ReportInfo($"QUIC connect to {endPoint.Address} port {endPoint.Port} failed: {words}");
        }
    }

    // An attempt that fails once the connect's limit, -m's too, has passed: curl times the connect out, and the error it
    // prints is the receive failure's text, or for any other failure the timeout's (curl 8.24.0, ADR-1761).
    private MultiplexedConnectResult FailedAfterTheConnectLimit(QuicDialRequest request, QuicHandshakeFailure failure)
    {
        var milliseconds = (long)_timeProvider.GetElapsedTime(request.Started).TotalMilliseconds;
        var timedOut = TcpConnector.ConnectionTimeoutMessage(milliseconds, isEndedByMaxTime: false);
        request.Target.Events.ReportInfo(timedOut);
        ReportFailedToConnectAfterTheTimeout(request, milliseconds);
        return MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, failure.IsReceiveFailure ? failure.Message : timedOut);
    }

    private static void ReportFailedToConnectAfterTheTimeout(QuicDialRequest request, long milliseconds) =>
        request.Target.Events.ReportInfo($"{request.FailedToConnect} after {milliseconds} ms: {WordsOf(CurlExitCode.OperationTimedOut)}");

    // --connect-timeout counts from the connect's start, across every address (ADR-0117), and the
    // message never names less than it (ADR-1457). Only a connect with a limit times out. -m ending it gives the timeout
    // line alone; --connect-timeout follows it with "Failed to connect to", and, when it ends a handshake, puts ngtcp2's
    // handshake expiry before it and makes that the error (curl 8.24.0, BL-7130).
    private MultiplexedConnectResult TimedOut(QuicDialRequest request, string? handshakeExpiry) =>
        // Beside an attempt that already failed, curl's error is the timeout's, not the handshake expiry's (measured, BL-7298).
        request.Race.TimeOutOnce(() => ReportTimedOut(request, request.Race.HasFailure ? null : handshakeExpiry));

    private MultiplexedConnectResult ReportTimedOut(QuicDialRequest request, string? handshakeExpiry)
    {
        var milliseconds = TcpConnector.TimedOutMilliseconds(_timeProvider.GetElapsedTime(request.Started), request.ConnectTimeout.GetValueOrDefault());
        var message = TcpConnector.ConnectionTimeoutMessage(milliseconds, request.IsConnectLimitMaxTime);
        if (request.IsConnectLimitMaxTime)
        {
            request.Target.Events.ReportInfo(message);
            return MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, message);
        }

        if (handshakeExpiry is not null)
        {
            request.Target.Events.ReportInfo(handshakeExpiry);
        }

        request.Target.Events.ReportInfo(message);
        ReportFailedToConnectAfterTheTimeout(request, milliseconds);
        return MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, handshakeExpiry ?? message);
    }
}

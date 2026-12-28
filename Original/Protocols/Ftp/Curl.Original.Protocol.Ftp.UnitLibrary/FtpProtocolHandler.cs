using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Serves the <c>ftp</c> and <c>ftps</c> schemes: logs in, opens a passive or active data
/// connection and downloads the file the URL names, lists the directory a URL ending in
/// <c>/</c> names, or with <c>-T</c> uploads to the file the URL names, as curl 8.21.0 does.
/// </summary>
/// <remarks>
/// <para>
/// The login is <c>anonymous</c> with the password <c>ftp@example.com</c>, curl's
/// defaults, unless <see cref="ITransferContext.Credentials" /> names a user. The whole
/// conversation, and which failure ends with which exit code, is described on
/// <see cref="FtpSession" />; every step was measured against curl 8.21.0 with
/// <c>Record-CurlExchange.ps1 -Ftp</c> (BL-431). A refused login is exit 67
/// (<see cref="CurlExitCode.LoginDenied" />) with <c>Access denied: 430</c> for a
/// <c>430</c> reply. Once logged in or refused, the result's
/// <see cref="TransferReport.ResponseCode" /> is the code of the last reply read at the end of
/// the transfer, as curl 8.21.0 reports <c>%{response_code}</c> for FTP (BL-392).
/// </para>
/// <para>
/// When <see cref="ITransferContext.Proxy" /> is set both connections are tunnelled
/// through it; the connector opens the tunnels (ADR-0056). A failed connect is returned as
/// the connector reported it. <see cref="ITransferContext.Range" />,
/// <see cref="ITransferContext.ResumeFrom" /> and <see cref="ITransferContext.NoBody" />
/// are honoured as curl 8.21.0 honours <c>-r</c>, <c>-C</c> and <c>-I</c> (BL-438), and
/// <see cref="ITransferContext.Upload" /> is sent with <c>STOR</c>, or <c>APPE</c> when
/// <c>-C</c> resumes it (BL-439). <see cref="ITransferContext.FtpDisableEpsv" />,
/// <see cref="ITransferContext.FtpSkipPasvIp" />, <see cref="ITransferContext.FtpFileMethod" />,
/// <see cref="ITransferContext.FtpCreateDirectories" />, <see cref="ITransferContext.ListOnly" />
/// and <see cref="ITransferContext.QuoteCommands" /> are honoured as curl 8.21.0 honours
/// <c>--disable-epsv</c>, <c>--no-ftp-skip-pasv-ip</c>, <c>--ftp-method</c>,
/// <c>--ftp-create-dirs</c>, <c>-l</c> and <c>-Q</c> (BL-436).
/// </para>
/// <para>
/// <see cref="ITransferContext.FtpPort" /> and <see cref="ITransferContext.FtpUseEprt" />
/// select active mode as <c>-P</c> and <c>--disable-eprt</c> do; an <c>ftps</c> URL makes
/// the control connection TLS from the start, and <see cref="ITransferContext.SslLevel" />
/// and <see cref="ITransferContext.FtpSslControlOnly" /> upgrade an <c>ftp</c> one with
/// <c>AUTH</c> as <c>--ssl</c>, <c>--ssl-reqd</c> and <c>--ftp-ssl-control</c> do (BL-437,
/// ADR-0102); a host name given to <c>-P</c> is resolved through the injected
/// <see cref="IDnsResolver" /> (BL-466, ADR-0108), after the injected
/// <see cref="INetworkInterfaceLookup" /> finds no interface of that name (BL-474, ADR-0110).
/// The other FTP-only options are not implemented yet.
/// Cancellation leaves as an exception.
/// </para>
/// </remarks>
public sealed class FtpProtocolHandler : IProtocolHandler
{
    /// <summary>The port an <c>ftp</c> URL without one connects to.</summary>
    private const int DefaultPort = 21;

    /// <summary>The port an <c>ftps</c> URL without one connects to.</summary>
    private const int DefaultSecurePort = 990;

    /// <summary>The scheme whose control connection is TLS from its first byte.</summary>
    private const string ImplicitTlsScheme = "ftps";

    /// <summary>
    /// The one scheme a handler built with a connector only serves, as curl 8.21.0's
    /// <c>--version</c> protocol list names it.
    /// </summary>
    private static readonly string[] PlaintextSchemes = ["ftp"];

    /// <summary>The schemes a handler that can secure its connections serves.</summary>
    private static readonly string[] Schemes = ["ftp", ImplicitTlsScheme];

    private readonly IConnector connector;

    private readonly IConnector dataConnector;

    private readonly IConnectionListener listener;

    private readonly ITlsProvider tlsProvider;

    private readonly IDnsResolver dnsResolver;

    private readonly INetworkInterfaceLookup interfaceLookup;

    private readonly string[] schemes;

    private readonly FtpActiveAddressCache activeAddresses = new();

    /// <summary>
    /// Initializes a handler that serves <c>ftp</c> in passive mode over plaintext only: with
    /// no listener, <c>-P</c> fails with exit 30, and with no TLS, an accepted <c>AUTH</c> or
    /// <c>PROT P</c> fails with exit 64.
    /// </summary>
    /// <param name="connector">
    /// Supplies the control connection to the URL's host and port (21 unless the URL names
    /// one), and the data connection to the same host and the port the server offers
    /// (ADR-0005). No <see cref="System.Net.Sockets.Socket" /> is ever constructed here.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="connector" /> is <see langword="null" />.</exception>
    public FtpProtocolHandler(IConnector connector)
        : this(connector, connector, UnavailableConnectionListener.Instance, UnavailableTlsProvider.Instance, UnavailableDnsResolver.Instance, UnavailableNetworkInterfaceLookup.Instance, PlaintextSchemes)
    {
    }

    /// <summary>
    /// Initializes a handler that serves <c>ftp</c> and <c>ftps</c>, in passive or active
    /// mode, over plaintext or TLS (ADR-0102).
    /// </summary>
    /// <param name="connector">
    /// Supplies the control connection, made with TLS for <c>ftps</c> (port 990 unless the URL
    /// names one), and the passive data connection.
    /// </param>
    /// <param name="listener">Binds the port the server connects back to under <c>-P</c>.</param>
    /// <param name="tlsProvider">
    /// Upgrades the control connection after an accepted <c>AUTH</c>, and each data connection
    /// after an accepted <c>PROT P</c>.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public FtpProtocolHandler(IConnector connector, IConnectionListener listener, ITlsProvider tlsProvider)
        : this(connector, listener, tlsProvider, UnavailableDnsResolver.Instance)
    {
    }

    /// <summary>
    /// Initializes a handler that serves <c>ftp</c> and <c>ftps</c>, in passive or active
    /// mode, over plaintext or TLS, and resolves a host name given to <c>-P</c> to the address
    /// it listens on and announces (ADR-0108).
    /// </summary>
    /// <param name="connector">
    /// Supplies the control connection, made with TLS for <c>ftps</c> (port 990 unless the URL
    /// names one), and the passive data connection.
    /// </param>
    /// <param name="listener">Binds the port the server connects back to under <c>-P</c>.</param>
    /// <param name="tlsProvider">
    /// Upgrades the control connection after an accepted <c>AUTH</c>, and each data connection
    /// after an accepted <c>PROT P</c>.
    /// </param>
    /// <param name="dnsResolver">Resolves a <c>-P</c> host name; its first address is the one used.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public FtpProtocolHandler(IConnector connector, IConnectionListener listener, ITlsProvider tlsProvider, IDnsResolver dnsResolver)
        : this(connector, listener, tlsProvider, dnsResolver, UnavailableNetworkInterfaceLookup.Instance)
    {
    }

    /// <summary>
    /// Initializes a handler that serves <c>ftp</c> and <c>ftps</c>, in passive or active
    /// mode, over plaintext or TLS, and takes a name given to <c>-P</c> as a network
    /// interface's address when <paramref name="interfaceLookup" /> finds an interface of that
    /// name, otherwise as a host name to resolve (ADR-0108, ADR-0110).
    /// </summary>
    /// <param name="connector">
    /// Supplies the control connection, made with TLS for <c>ftps</c> (port 990 unless the URL
    /// names one), and the passive data connection.
    /// </param>
    /// <param name="listener">Binds the port the server connects back to under <c>-P</c>.</param>
    /// <param name="tlsProvider">
    /// Upgrades the control connection after an accepted <c>AUTH</c>, and each data connection
    /// after an accepted <c>PROT P</c>.
    /// </param>
    /// <param name="dnsResolver">Resolves a <c>-P</c> host name; its first address is the one used.</param>
    /// <param name="interfaceLookup">
    /// Finds a <c>-P</c> interface name's addresses; the first of the control connection's
    /// family and IPv6 scope is the one used.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public FtpProtocolHandler(
        IConnector connector,
        IConnectionListener listener,
        ITlsProvider tlsProvider,
        IDnsResolver dnsResolver,
        INetworkInterfaceLookup interfaceLookup)
        : this(connector, connector, listener, tlsProvider, dnsResolver, interfaceLookup, Schemes)
    {
    }

    /// <summary>
    /// Initializes a handler that serves <c>ftp</c> and <c>ftps</c> as the five-argument
    /// constructor does, but opens each passive data connection through
    /// <paramref name="dataConnector" />, one that holds the connect to no limit of its own: the
    /// handler cancels it once <c>--connect-timeout</c> has passed (ADR-1738).
    /// </summary>
    /// <param name="connector">
    /// Supplies the control connection, made with TLS for <c>ftps</c> (port 990 unless the URL
    /// names one).
    /// </param>
    /// <param name="dataConnector">Supplies the passive data connection.</param>
    /// <param name="listener">Binds the port the server connects back to under <c>-P</c>.</param>
    /// <param name="tlsProvider">
    /// Upgrades the control connection after an accepted <c>AUTH</c>, and each data connection
    /// after an accepted <c>PROT P</c>.
    /// </param>
    /// <param name="dnsResolver">Resolves a <c>-P</c> host name; its first address is the one used.</param>
    /// <param name="interfaceLookup">
    /// Finds a <c>-P</c> interface name's addresses; the first of the control connection's
    /// family and IPv6 scope is the one used.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public FtpProtocolHandler(
        IConnector connector,
        IConnector dataConnector,
        IConnectionListener listener,
        ITlsProvider tlsProvider,
        IDnsResolver dnsResolver,
        INetworkInterfaceLookup interfaceLookup)
        : this(connector, dataConnector, listener, tlsProvider, dnsResolver, interfaceLookup, Schemes)
    {
    }

    private FtpProtocolHandler(
        IConnector connector,
        IConnector dataConnector,
        IConnectionListener listener,
        ITlsProvider tlsProvider,
        IDnsResolver dnsResolver,
        INetworkInterfaceLookup interfaceLookup,
        string[] schemes)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(dataConnector);
        ArgumentNullException.ThrowIfNull(listener);
        ArgumentNullException.ThrowIfNull(tlsProvider);
        ArgumentNullException.ThrowIfNull(dnsResolver);
        ArgumentNullException.ThrowIfNull(interfaceLookup);
        this.connector = connector;
        this.dataConnector = dataConnector;
        this.listener = listener;
        this.tlsProvider = tlsProvider;
        this.dnsResolver = dnsResolver;
        this.interfaceLookup = interfaceLookup;
        this.schemes = schemes;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => schemes;

    /// <summary>
    /// Gets a value indicating whether each transfer writes curl 8.21.0's <c>--trace-config ftp</c>
    /// lines, <c>[FTP] ...</c>, from the FTP state machine through the transfer's events (BL-1162).
    /// </summary>
    public bool TracesStateMachine { get; init; }

    /// <summary>
    /// Gets the hooks that turn wildcard matching on, as libcurl's <c>CURLOPT_WILDCARDMATCH</c>
    /// does (BL-2478, ADR-0615): a download URL whose last path part is a pattern
    /// (<c>ftp://host/dir/*.txt</c>) lists the directory and downloads each match in turn.
    /// <see langword="null" />, the default, leaves wildcard matching off.
    /// </summary>
    public IFtpWildcardHooks? WildcardHooks { get; init; }

    /// <summary>
    /// Gets a value indicating whether a new control connection's connect phase stops after the login,
    /// before <c>PWD</c>, and waits there until the transfer is cancelled or its connect phase times out,
    /// as upstream's debug build does for its first transfer under <c>CURL_FTP_PWD_STOP</c> (upstream
    /// test753, BL-2636, ADR-0687). <see langword="false" />, the default, sends <c>PWD</c> as a release build does.
    /// </summary>
    public bool StopsBeforeEntryPath { get; init; }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="context" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <see cref="ITransferContext.CancellationToken" /> was cancelled.
    /// </exception>
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return (await RunSessionAsync(context, static async session => new FtpConnectOnlyOutcome(await session.RunAsync().ConfigureAwait(false), null)).ConfigureAwait(false)).Result;
    }

    /// <summary>
    /// Connects and runs only FTP's connect phase exactly as <see cref="ExecuteAsync" /> does -
    /// the greeting, <c>AUTH</c> under <c>--ssl-reqd</c> or the <c>ftps</c> scheme, <c>USER</c>,
    /// <c>PASS</c>, <c>PBSZ</c>, <c>PROT</c> and <c>PWD</c>, with the same <c>-v</c> lines and
    /// failures - then sends nothing more and hands back the open control connection: libcurl
    /// 8.22.0's <c>CURLOPT_CONNECT_ONLY</c> 1 for an <c>ftp://</c> URL, whose <c>ftp_connect</c>
    /// is the whole of its perform (BL-2705).
    /// </summary>
    /// <param name="context">The transfer to connect for; its URL's path is not used.</param>
    /// <returns>
    /// The open control connection, which the caller then owns, or the failure the tool's
    /// transfer would end with (a refused login is exit 67, <c>Access denied: 530</c>), its
    /// connection closed.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="context" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <see cref="ITransferContext.CancellationToken" /> was cancelled.
    /// </exception>
    public async ValueTask<FtpConnectOnlyOutcome> ConnectOnlyAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await RunSessionAsync(context, static session => session.ConnectOnlyAsync()).ConfigureAwait(false);
    }

    /// <summary>
    /// Connects the control connection and runs <paramref name="run" /> on a session over it;
    /// the connection is closed unless the outcome hands it back.
    /// </summary>
    private async ValueTask<FtpConnectOnlyOutcome> RunSessionAsync(ITransferContext context, Func<FtpSession, ValueTask<FtpConnectOnlyOutcome>> run)
    {
        long started = context.TimeProvider.GetTimestamp();
        bool implicitTls = context.Url.Scheme == ImplicitTlsScheme;
        var trace = new FtpStateTrace(context.Events, TracesStateMachine);
        trace.SetupConnection();
        var connectEvents = new ConnectionOpenedCapturingTransferEvents(context.Events) { HoldsInfoLine = true };
        string loginKey = FtpKeptConnection.LoginKeyOf(context);

        // The pool asks before it reports a reuse, so a session of another login is passed over and kept, unannounced.
        ConnectTarget target = ControlTargetOf(context, implicitTls, connectEvents) with { AcceptsKeptSession = session => ((FtpKeptConnection)session).Serves(loginKey) };
        ConnectResult connected;
        try
        {
            connected = await ConnectControlAsync(target, loginKey, context.CancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException cancelled) when (context.Proxy is not null)
        {
            // -m ended the wait for the proxy: curl has counted the connection to it (curl 8.24.0, BL-7221).
            cancelled.Data["Curl.Engine.TransferReport"] = new TransferReport { ConnectionCount = 1 };
            throw;
        }

        if (connected.Connection is not { } connection)
        {
            // curl 8.22.0 closes every control connection it could not open (measured, BL-6083).
            context.Events.ReportInfo(FtpTransferMessages.ClosingConnection(connected.ConnectionNumber));
            TransferResult failed = FailedConnectResult(context, connected, connected.ErrorMessage!);
            new FtpDiagnosticLog(context.DiagnosticLog).Failed(failed);
            return new FtpConnectOnlyOutcome(failed, null);
        }

        var name = new FtpControlConnectionName(connected.ConnectionNumber, target.Host, target.Port);
        FtpKeptConnection? reused = connected.IsReused ? connection.Session as FtpKeptConnection : null;
        return await CloseUnlessHandedBackAsync(connection, () => TransferAsync(connection, name, connectEvents.Opened, context, implicitTls, started, connected.Timings, connected.IsReused ? [] : connected.PeerCertificates, connected.ProxyAuthorizationSent, trace, reused, run)).ConfigureAwait(false);
    }

    /// <summary>The control connection's target: the URL's host, and its port or the scheme's default.</summary>
    private static ConnectTarget ControlTargetOf(ITransferContext context, bool implicitTls, ITransferEvents connectEvents)
    {
        CurlUrl url = context.Url;
        int defaultPort = implicitTls ? DefaultSecurePort : DefaultPort;
        return new ConnectTarget(url.IdnHost, url.IsDefaultPort ? defaultPort : url.Port, implicitTls)
        {
            Proxy = context.Proxy,
            Events = connectEvents,
            DiagnosticLog = context.DiagnosticLog,
            TcpIoTrace = FtpTcpIoTraces.ForControl(implicitTls, FtpTlsRequirements.Of(context)),
            PoolScheme = url.Scheme,
            FailsOnHttpErrorStatus = FailsOnProxyStatus(context),
        };
    }

    /// <summary>
    /// Whether <c>-f</c> fails the transfer when a proxy refuses a connection's CONNECT, as
    /// <see cref="ConnectTarget.FailsOnHttpErrorStatus" /> tells the connector;
    /// <c>--fail-with-body</c> does not.
    /// </summary>
    internal static bool FailsOnProxyStatus(ITransferContext context) => context.Http?.Fail == HttpFailMode.Fail;

    /// <summary>
    /// The result of a control or data connect that failed: under <c>-f</c>, exit 22 when a proxy
    /// refused the CONNECT with 400 or above, naming the status, or curl's generic text when the
    /// <c>407</c> drew its authentication problem; otherwise the connector's exit code with
    /// <paramref name="connectorMessage" />, as curl 8.22.0 does (measured, BL-6083).
    /// </summary>
    internal static TransferResult FailedConnectResult(ITransferContext context, ConnectResult connected, string connectorMessage)
    {
        int status = connected.ProxyConnectResponseCode;
        if (FailsOnProxyStatus(context) && status >= 400)
        {
            string message = connected.IsProxyAuthenticationProblem
                ? FtpTransferMessages.HttpResponseCodeSaidError
                : FtpTransferMessages.RequestedUrlReturnedError(status);
            return TransferResult.Failure(CurlExitCode.HttpReturnedError, message);
        }

        return new TransferResult(connected.ExitCode, 0, connectorMessage)
        {
            IsConnectionRefused = connected.IsConnectionRefused,
            // A refused certificate's chain is still %{certs} (STD-529, ADR-1713).
            Report = connected.PeerCertificates.Count > 0 ? new TransferReport { PeerCertificates = connected.PeerCertificates } : null,
        };
    }

    /// <summary>
    /// Runs <paramref name="run" /> and closes <paramref name="connection" /> afterwards, even when
    /// it throws, unless its outcome hands the connection back.
    /// </summary>
    private static async ValueTask<FtpConnectOnlyOutcome> CloseUnlessHandedBackAsync(IConnection connection, Func<ValueTask<FtpConnectOnlyOutcome>> run)
    {
        var lease = new FtpConnectionLease(connection);
        await using (lease.ConfigureAwait(false))
        {
            FtpConnectOnlyOutcome outcome = await run().ConfigureAwait(false);
            lease.IsHandedBack = outcome.Connection is not null;
            return outcome;
        }
    }

    /// <summary>
    /// Connects the control connection, which the run's connection cache may serve from a
    /// connection a previous URL left intact (BL-1981), as curl 8.21.0 reuses an FTP
    /// connection only for the same login. The cache passes over one kept for another login
    /// (<see cref="ConnectTarget.AcceptsKeptSession" />, BL-7217); one a connector hands out
    /// all the same is closed, and the connect tried again, so it is never used.
    /// </summary>
    private async ValueTask<ConnectResult> ConnectControlAsync(ConnectTarget target, string loginKey, CancellationToken cancellationToken)
    {
        ConnectResult connected = await connector.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        while (connected is { IsReused: true, Connection: { Session: FtpKeptConnection kept } connection } && !kept.Serves(loginKey))
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            connected = await connector.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        }

        return connected;
    }

    private async ValueTask<FtpConnectOnlyOutcome> TransferAsync(IConnection control, FtpControlConnectionName name, ConnectionOpenedEvent? controlOpened, ITransferContext context, bool implicitTls, long started, ConnectTimings? controlConnectTimings, IReadOnlyList<ReadOnlyMemory<byte>> controlPeerCertificates, string? controlProxyAuthorization, FtpStateTrace trace, FtpKeptConnection? reused, Func<FtpSession, ValueTask<FtpConnectOnlyOutcome>> run)
    {
        var connections = new FtpSessionConnections(dataConnector, listener, tlsProvider, dnsResolver, interfaceLookup, controlOpened, activeAddresses);
        using var connectPhase = new FtpConnectPhaseLimit(context, started);
        var session = new FtpSession(connections, new FtpControlChannel(control, context.Events, connectPhase.Token, new FtpDiagnosticLog(context.DiagnosticLog), context.DumpHeaderOutput), name, context, implicitTls, connectPhase, trace, reused, WildcardHooks) { StopsBeforeEntryPath = StopsBeforeEntryPath, TransferStarted = started, ControlConnectTimings = controlConnectTimings, ControlPeerCertificates = controlPeerCertificates, ProxyAuthorizationLastSent = controlProxyAuthorization };
        await using (session.ConfigureAwait(false))
        {
            return await run(session).ConfigureAwait(false);
        }
    }
}

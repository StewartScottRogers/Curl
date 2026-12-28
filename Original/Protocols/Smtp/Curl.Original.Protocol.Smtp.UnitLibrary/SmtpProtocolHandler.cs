using System.Globalization;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Serves the <c>smtp</c> and <c>smtps</c> schemes: connects, reads the greeting, greets
/// with <c>EHLO</c> (or <c>HELO</c>), upgrades with <c>STARTTLS</c> as <c>--ssl</c> and
/// <c>--ssl-reqd</c> ask, and closes with <c>QUIT</c>, as curl 8.21.0 does (BL-540); a
/// successful transfer leaves the connection greeted for the next URL with the same login
/// instead, which sends <c>QUIT</c> only when the run ends (<see cref="SmtpKeptConnection" />, BL-3181).
/// </summary>
/// <remarks>
/// <para>
/// The connection goes to the URL's host and port (25 for <c>smtp</c>, 465 for <c>smtps</c>
/// unless the URL names one), through <see cref="ITransferContext.Proxy" /> when one is set;
/// an <c>smtps</c> connection is TLS from its first byte (ADR-0121 §4). A failed connect is
/// returned as the connector reported it, but under <c>-f</c> a proxy that refuses the CONNECT
/// with 400 or above makes it exit 22 (BL-6085). The <c>EHLO</c> domain is the URL's path
/// (<see cref="SmtpEhloDomain" />), and the conversation and the exit code of each other
/// failure are described on <see cref="SmtpSession" />.
/// </para>
/// <para>
/// With <c>-T</c> and at least one <c>--mail-rcpt</c> the open session sends the message
/// (<see cref="SmtpMailTransaction" />, BL-542), after authenticating with <c>AUTH</c> when
/// the handler was given an <see cref="ISaslAuthenticator" /> (<see cref="SmtpSaslAuthentication" />,
/// BL-541). Without an upload or without a recipient it sends <c>VRFY</c>, <c>EXPN</c>,
/// <c>HELP</c> or the <c>-X</c> command and writes the replies to the output
/// (<see cref="SmtpCommandTransfer" />, BL-543). Cancellation leaves as an exception.
/// </para>
/// </remarks>
public sealed class SmtpProtocolHandler : IProtocolHandler
{
    /// <summary>The scheme whose connection is TLS from its first byte.</summary>
    private const string ImplicitTlsScheme = "smtps";

    /// <summary>The key the engine reads a cancelled transfer's report from, spelled as <c>EndPointReportingProtocolHandler.ReportDataKey</c> spells it.</summary>
    private const string CancelledReportDataKey = "Curl.Engine.TransferReport";

    private static readonly string[] Schemes = ["smtp", ImplicitTlsScheme];

    /// <summary>Names this machine in <c>EHLO</c> for a URL with an empty path.</summary>
    private static readonly Func<string> MachineHostName = Dns.GetHostName;

    private readonly IConnector connector;

    private readonly ITlsProvider tlsProvider;

    private readonly ISaslAuthenticator? saslAuthenticator;

    private readonly Func<string> localHostName;

    private readonly SmtpCommandLineText commandLineText;

    /// <summary>
    /// Initializes a handler that serves <c>smtp</c> and <c>smtps</c>.
    /// </summary>
    /// <param name="connector">
    /// Supplies the connection to the URL's host and port, made with TLS for <c>smtps</c>
    /// (ADR-0005). No <see cref="System.Net.Sockets.Socket" /> is ever constructed here.
    /// </param>
    /// <param name="tlsProvider">Upgrades the connection after an accepted <c>STARTTLS</c>.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public SmtpProtocolHandler(IConnector connector, ITlsProvider tlsProvider)
        : this(connector, tlsProvider, saslAuthenticator: null, MachineHostName)
    {
    }

    /// <summary>
    /// Initializes a handler that serves <c>smtp</c> and <c>smtps</c> and authenticates with
    /// <c>AUTH</c> through <paramref name="saslAuthenticator" /> (ADR-0121).
    /// </summary>
    /// <param name="connector">Supplies the connection.</param>
    /// <param name="tlsProvider">Upgrades the connection after an accepted <c>STARTTLS</c>.</param>
    /// <param name="saslAuthenticator">Chooses the SASL mechanism and answers its challenges.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null" />.</exception>
    public SmtpProtocolHandler(IConnector connector, ITlsProvider tlsProvider, ISaslAuthenticator saslAuthenticator)
        : this(connector, tlsProvider, saslAuthenticator ?? throw new ArgumentNullException(nameof(saslAuthenticator)), MachineHostName)
    {
    }

    /// <summary>
    /// Initializes a handler that names <paramref name="localHostName" />'s answer in
    /// <c>EHLO</c> for a URL with an empty path, so a test need not depend on the machine.
    /// </summary>
    /// <param name="connector">Supplies the connection.</param>
    /// <param name="tlsProvider">Upgrades the connection after an accepted <c>STARTTLS</c>.</param>
    /// <param name="saslAuthenticator">
    /// Chooses the SASL mechanism, or <see langword="null" /> for a handler that never sends
    /// <c>AUTH</c>.
    /// </param>
    /// <param name="localHostName">Supplies the local machine's host name.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="connector" />, <paramref name="tlsProvider" /> or
    /// <paramref name="localHostName" /> is <see langword="null" />.
    /// </exception>
    internal SmtpProtocolHandler(
        IConnector connector, ITlsProvider tlsProvider, ISaslAuthenticator? saslAuthenticator, Func<string> localHostName)
        : this(connector, tlsProvider, saslAuthenticator, localHostName, SmtpCommandLineText.Platform)
    {
    }

    /// <summary>
    /// Initializes a handler that sends addresses in <paramref name="commandLineText" />'s
    /// argv bytes, so a test can pin each platform's bytes on any host.
    /// </summary>
    /// <param name="connector">Supplies the connection.</param>
    /// <param name="tlsProvider">Upgrades the connection after an accepted <c>STARTTLS</c>.</param>
    /// <param name="saslAuthenticator">
    /// Chooses the SASL mechanism, or <see langword="null" /> for a handler that never sends
    /// <c>AUTH</c>.
    /// </param>
    /// <param name="localHostName">Supplies the local machine's host name.</param>
    /// <param name="commandLineText">The argv encoding of the platform being matched.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="connector" />, <paramref name="tlsProvider" />,
    /// <paramref name="localHostName" /> or <paramref name="commandLineText" /> is
    /// <see langword="null" />.
    /// </exception>
    internal SmtpProtocolHandler(
        IConnector connector,
        ITlsProvider tlsProvider,
        ISaslAuthenticator? saslAuthenticator,
        Func<string> localHostName,
        SmtpCommandLineText commandLineText)
    {
        this.connector = connector ?? throw new ArgumentNullException(nameof(connector));
        this.tlsProvider = tlsProvider ?? throw new ArgumentNullException(nameof(tlsProvider));
        this.saslAuthenticator = saslAuthenticator;
        this.localHostName = localHostName ?? throw new ArgumentNullException(nameof(localHostName));
        this.commandLineText = commandLineText ?? throw new ArgumentNullException(nameof(commandLineText));
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => Schemes;

    /// <summary>
    /// Gets a value indicating whether each transfer writes curl 8.21.0's <c>--trace-config smtp</c>
    /// lines, <c>[SMTP] ...</c>, from the SMTP state machine through the transfer's events (BL-1163).
    /// </summary>
    public bool TracesStateMachine { get; init; }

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

        long started = context.TimeProvider.GetTimestamp();
        using var connectPhase = new SmtpConnectPhaseLimit(context, started);
        TransferResult result = await TransferAsync(context, connectPhase).ConfigureAwait(false);
        SmtpDiagnosticLogLines.TransferEnded(context.DiagnosticLog, result, context.TimeProvider, started);
        return result;
    }

    /// <summary>
    /// Whether <paramref name="value" /> holds a byte below 0x20, which curl 8.22.0 refuses in a
    /// user name or password: a CR or LF would end a command line and let a second command follow it.
    /// </summary>
    private static bool HasControlByte(string? value) => value is not null && value.Any(character => character < ' ');

    /// <summary>
    /// Connects, runs the session and writes the lines <c>-v</c> ends the transfer with.
    /// </summary>
    private async ValueTask<TransferResult> TransferAsync(ITransferContext context, SmtpConnectPhaseLimit connectPhase)
    {
        if (HasControlByte(context.Credentials?.UserName) || HasControlByte(context.Credentials?.Password))
        {
            // curl 8.22.0 refuses such credentials before it connects, so no command is sent (BL-2177).
            context.Events.ReportInfo(SmtpSessionMessages.CredentialsHaveControlCode);
            return TransferResult.Failure(CurlExitCode.BadFunctionArgument, SmtpSessionMessages.CredentialsHaveControlCode);
        }

        return await ConnectAndTransferAsync(context, connectPhase).ConfigureAwait(false);
    }

    /// <summary>
    /// Connects, runs the session once the EHLO domain is read from the URL and writes the
    /// lines <c>-v</c> ends the transfer with.
    /// </summary>
    private async ValueTask<TransferResult> ConnectAndTransferAsync(ITransferContext context, SmtpConnectPhaseLimit connectPhase)
    {
        CurlUrl url = context.Url;
        bool implicitTls = url.Scheme == ImplicitTlsScheme;
        var trace = new SmtpStateTrace(context.Events, TracesStateMachine);
        trace.SetupConnection();
        var connectEvents = new ConnectionOpenedCapturingTransferEvents(context.Events);
        var target = new ConnectTarget(url.IdnHost, url.Port, implicitTls)
        {
            Proxy = context.Proxy,
            Events = connectEvents,
            DiagnosticLog = context.DiagnosticLog,
            PoolScheme = url.Scheme,
            // The pool keys sessions by PoolScheme, so the one it asks about is this protocol's own.
            AcceptsKeptSession = session => ((SmtpKeptConnection)session).Serves(SmtpKeptConnection.LoginKeyOf(context)),
            FailsOnHttpErrorStatus = FailsOnProxyStatus(context),
        };
        string loginKey = SmtpKeptConnection.LoginKeyOf(context);
        long started = context.TimeProvider.GetTimestamp();
        ConnectResult connected = await ConnectAsync(target, loginKey, context.CancellationToken).ConfigureAwait(false);
        if (connected.Connection is not { } connection)
        {
            return EndFailedConnect(context, connected);
        }

        long connectEnded = context.TimeProvider.GetTimestamp();
        context.Progress.ReportTransferStarted();
        context.Progress.ReportControlPhaseBegan();
        await using (connection.ConfigureAwait(false))
        {
            var channel = new SmtpControlChannel(
                connection, context.Events, context.CancellationToken, context.DiagnosticLog, context.DumpHeaderOutput)
            {
                Trace = trace,
                TimeProvider = context.TimeProvider,
                ServerResponseTimeout = context.FtpServerResponseTimeout,
            };

            // curl reads the login options and decodes the path once connected, so malformed
            // ones still cost a connect (CGR-104).
            (TransferResult result, long? connectPhaseEnded, long? upgradeHandshakeEnded) = SmtpSaslAuthentication.AreLoginOptionsValid(context.Mail?.LoginOptions ?? url.DecodedOptions)
                && SmtpEhloDomain.Read(url, localHostName) is { } domain
                ? await RunSessionAsync(channel, context, connectPhase, domain, implicitTls, connectEvents.Opened, KeptConnectionOf(connected, loginKey, context), connected.ConnectionNumber).ConfigureAwait(false)
                : (TransferResult.Failure(CurlExitCode.UrlMalformat, SmtpSessionMessages.MalformedUrl) with { IsErrorMessageEchoed = true }, null, null);
            context.Progress.ReportTransferDone();
            ReportConnectionEnd(context.Events, result, channel, target, connected.ConnectionNumber);
            return StampTimings(WithColonReplyLines(result, channel), context, started, connected, connectEnded, connectPhaseEnded, upgradeHandshakeEnded);
        }
    }

    /// <summary>
    /// Writes the lines curl's <c>-v</c> ends an SMTP transfer with (BL-546): a failure's message, but for those
    /// curl writes no line for (<see cref="MessagesWithoutAFailureLine" />), then, once the message is sent or on
    /// success, <c>Connection #N to host H:P left intact</c>; otherwise <c>shutting down connection #N</c> when
    /// <c>QUIT</c> was sent or an open session lost its connection, and <c>closing connection #N</c> else, measured
    /// with curl 8.24.0 (STD-589). The <c>--trace-config smtp</c> end lines come just before the connection's
    /// line, after the failure's message (measured, BL-1163).
    /// </summary>
    private static void ReportConnectionEnd(ITransferEvents events, TransferResult result, SmtpControlChannel channel, ConnectTarget target, long connectionNumber)
    {
        if (result.ExitCode != CurlExitCode.Ok && WritesFailureLine(result))
        {
            events.ReportInfo(result.ErrorMessage!);
        }

        channel.Trace.Ended(result.ExitCode);
        events.ReportInfo(ConnectionEndLine(result, channel, target, connectionNumber));
    }

    private static string ConnectionEndLine(TransferResult result, SmtpControlChannel channel, ConnectTarget target, long connectionNumber)
    {
        if (result.ExitCode == CurlExitCode.Ok || channel.MessageSent)
        {
            return SmtpConnectionInfoLines.LeftIntact(connectionNumber, target.Host, target.Port);
        }

        return IsShutDown(result, channel) ? SmtpConnectionInfoLines.ShuttingDown(connectionNumber) : SmtpConnectionInfoLines.Closing(connectionNumber);
    }

    /// <summary>
    /// Whether curl calls the failed connection's end a shut down: <c>QUIT</c> was sent, or an open session lost
    /// its connection while awaiting a reply (STD-589).
    /// </summary>
    private static bool IsShutDown(TransferResult result, SmtpControlChannel channel)
        => channel.QuitSent || (channel.IsSessionOpen && result.ExitCode == CurlExitCode.RecvError);
    /// <summary>
    /// False for <c>Login denied</c> and <c>Failed sending data to the peer</c>, which curl
    /// writes no <c>-v</c> line for (BL-1061, BL-1243).
    /// </summary>
    private static bool WritesFailureLine(TransferResult result)
        => !result.IsErrorMessageEchoed && !MessagesWithoutAFailureLine.Contains(result.ErrorMessage);

    /// <summary>The messages of the failures curl 8.24.0 writes no <c>-v</c> line of its own for (STD-589).</summary>
    private static readonly string[] MessagesWithoutAFailureLine =
    [
        SmtpSessionMessages.LoginDenied,
        SmtpSessionMessages.SendFailed,
        SmtpSessionMessages.ReplyLineTooLarge,
        SmtpSessionMessages.WeirdServerReply,
        TimeoutWasReached,
    ];

    /// <summary>curl's words for <c>-m</c> passing while a completion is awaited, which no <c>failf</c> writes.</summary>
    private const string TimeoutWasReached = "Timeout was reached";

    /// <summary>
    /// Whether <c>-f</c> fails the transfer when a proxy refuses the connection's CONNECT, as
    /// <see cref="ConnectTarget.FailsOnHttpErrorStatus" /> tells the connector;
    /// <c>--fail-with-body</c> does not.
    /// </summary>
    private static bool FailsOnProxyStatus(ITransferContext context) => context.Http?.Fail == HttpFailMode.Fail;

    /// <summary>
    /// Writes the <c>closing connection #N</c> line curl 8.22.0's <c>-v</c> ends every failed
    /// connect with, and gives the transfer's result: under <c>-f</c>, exit 22 when a proxy
    /// refused the CONNECT with 400 or above, naming the status, or curl's generic text when the
    /// <c>407</c> drew its authentication problem; otherwise the connector's exit code and
    /// message (measured, BL-6085).
    /// </summary>
    private static TransferResult EndFailedConnect(ITransferContext context, ConnectResult connected)
    {
        context.Events.ReportInfo(SmtpConnectionInfoLines.Closing(connected.ConnectionNumber));
        int status = connected.ProxyConnectResponseCode;
        if (FailsOnProxyStatus(context) && status >= 400)
        {
            string message = connected.IsProxyAuthenticationProblem
                ? "HTTP response code said error"
                : string.Create(CultureInfo.InvariantCulture, $"The requested URL returned error: {status}");
            return TransferResult.Failure(CurlExitCode.HttpReturnedError, message);
        }

        return new TransferResult(connected.ExitCode, 0, connected.ErrorMessage)
        {
            IsConnectionRefused = connected.IsConnectionRefused,
            // A refused certificate's chain is still %{certs} (STD-529, ADR-1713).
            Report = connected.PeerCertificates.Count > 0 ? new TransferReport { PeerCertificates = connected.PeerCertificates } : null,
        };
    }

    /// <summary>
    /// Connects, which the run's connection cache may serve from a connection a previous URL
    /// left greeted (BL-3181); one kept for another login stays in the cache, to be closed with its <c>QUIT</c> at exit, and
    /// the connect tried again, as curl reuses an SMTP connection only for the same login.
    /// </summary>
    private async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, string loginKey, CancellationToken cancellationToken)
    {
        ConnectResult connected = await connector.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        List<IConnection> otherLogins = [];
        while (connected is { IsReused: true, Connection: { Session: SmtpKeptConnection kept } connection } && !kept.Serves(loginKey))
        {
            otherLogins.Add(connection);
            connected = await connector.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        }

        await ReturnToCacheAsync(otherLogins).ConfigureAwait(false);

        return connected;
    }

    /// <summary>Hands connections kept for another login back to the run's connection cache, still open.</summary>
    private static async ValueTask ReturnToCacheAsync(List<IConnection> connections)
    {
        foreach (IConnection connection in connections)
        {
            connection.MarkReusable();
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The session a reused connection holds, or a new one for a connection opened for this URL.
    /// </summary>
    private static SmtpKeptConnection KeptConnectionOf(ConnectResult connected, string loginKey, ITransferContext context)
        => connected is { IsReused: true, Connection.Session: SmtpKeptConnection reused }
            ? reused.ResumedOn(connected.Connection!)
            : new SmtpKeptConnection(connected.Connection!, loginKey, context.TimeProvider);

    private async ValueTask<(TransferResult Result, long? ConnectPhaseEnded, long? UpgradeHandshakeEnded)> RunSessionAsync(
        SmtpControlChannel channel, ITransferContext context, SmtpConnectPhaseLimit connectPhase, string domain, bool implicitTls, ConnectionOpenedEvent? opened, SmtpKeptConnection kept, long connectionNumber)
    {
        var session = new SmtpSession(channel, tlsProvider, saslAuthenticator, context, domain, implicitTls, commandLineText, opened, kept, connectPhase);
        await using (session.ConfigureAwait(false))
        {
            TransferResult result;
            try
            {
                result = await session.RunAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException cancelled)
            {
                // -m passing during a wait ends the transfer with exit 28; the engine takes this report off the
                // exception so %{response_code} is 000, or 354 once DATA was accepted, as curl 8.24.0 reports it (STD-514).
                cancelled.Data[CancelledReportDataKey] = new TransferReport
                {
                    ResponseCode = channel.ReplyCodeKeptByTimeout,
                    UploadSize = channel.MessageBytesSent,
                    RequestSize = channel.MessageBytesSent,
                };
                // The engine writes this after its own line, as curl does (STD-578).
                cancelled.Data["Curl.Engine.ClosingConnectionLine"] = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"closing connection #{connectionNumber}");
                throw;
            }

            return (session.UpgradePeerCertificates.Count > 0 && result.Report is { } report ? result with { Report = report with { PeerCertificates = session.UpgradePeerCertificates } } : result, session.ConnectPhaseEnded, session.UpgradeHandshakeEnded);
        }
    }

    /// <summary>
    /// Gives every result, failed or not, the reply lines holding a colon that <c>%{num_headers}</c>
    /// counts (STD-324).
    /// </summary>
    internal static TransferResult WithColonReplyLines(TransferResult result, SmtpControlChannel channel)
        => channel.ColonReplyLines.Count == 0
            ? result
            : result with { Report = (result.Report ?? new TransferReport()) with { PseudoHeaders = channel.ColonReplyLines } };

    /// <summary>
    /// Gives a successful transfer the timings behind <c>%{time_connect}</c>, <c>%{time_pretransfer}</c>,
    /// <c>%{time_posttransfer}</c>, <c>%{time_starttransfer}</c> and <c>%{time_total}</c> (BL-5473):
    /// the pre- and post-transfer stamps are taken when the session's login ended (STD-271), <c>%{time_appconnect}</c> when its <c>STARTTLS</c> handshake ended, and the first byte
    /// when the transfer completed, so <c>connect &lt;= pretransfer &lt;= starttransfer &lt;= total</c>.
    /// A failure keeps the report it has; every success here carries one.
    /// </summary>
    private static TransferResult StampTimings(TransferResult result, ITransferContext context, long started, ConnectResult connected, long connectEnded, long? connectPhaseEnded, long? upgradeHandshakeEnded)
    {
        if (!result.IsSuccess)
        {
            return result;
        }

        long completed = context.TimeProvider.GetTimestamp();
        var timings = MailTransferTimings.Of(started, connected.Timings, connectEnded, connectPhaseEnded, upgradeHandshakeEnded, completed);
        return result with { Report = result.Report! with { Timings = timings, PeerCertificates = result.Report.PeerCertificates.Count > 0 ? result.Report.PeerCertificates : connected.IsReused ? [] : connected.PeerCertificates } };
    }
}

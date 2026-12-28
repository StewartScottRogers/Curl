using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// One POP3 conversation on an open connection: the greeting, <c>CAPA</c>, the <c>STLS</c>
/// upgrade <c>--ssl</c> and <c>--ssl-reqd</c> ask for, the login, <c>LIST</c>, <c>RETR</c> or
/// <c>-X</c>'s command, and <c>QUIT</c>, each step and each failure's exit code measured on curl 8.21.0 with
/// <c>Record-CurlExchange.ps1 -Pop3</c> (BL-547, BL-548, BL-549, BL-550).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Login options (<c>--login-options</c>, else the URL's) that curl refuses are exit 3
/// before a byte is read or sent (<see cref="Pop3LoginOptions" />).</item>
/// <item>After <c>CAPA</c> and any upgrade, the session logs in as <see cref="Pop3Login" />
/// describes; a login failure sends no <c>QUIT</c>.</item>
/// <item>A URL naming no message sends <c>LIST</c>, one naming <c>&lt;id&gt;</c> sends
/// <c>RETR &lt;id&gt;</c> (<see cref="Pop3MessageId" />), and <c>-X</c> and <c>-l</c> change
/// the command and whether its answer has a body as <see cref="Pop3Command" /> describes; an
/// id or <c>-X</c> command with a control character is exit 3 after the login, and
/// <c>QUIT</c> is still sent. An answer other than <c>+OK</c> is exit 8,
/// <c>Weird server reply</c>, and <c>QUIT</c> is still sent. A body is written as
/// <see cref="Pop3BodyDecoder" /> decodes it; the server closing before its terminator is
/// exit 18 <c>POP3 response ended before the end-of-body marker</c> with no <c>QUIT</c>, after
/// what had arrived was written. A body that runs past <c>--max-filesize</c> is written up to
/// the limit and is exit 63, and <c>QUIT</c> is still sent (BL-1291).</item>
/// <item>A greeting that does not start <c>+OK</c> is exit 8,
/// <c>Got unexpected pop3-server response</c>. The greeting's APOP timestamp is kept in
/// <see cref="ApopTimestamp" />.</item>
/// <item><c>CAPA</c> is always sent, and its answer kept in <see cref="Capabilities" />; a
/// refusal leaves no capabilities and the session carries on.</item>
/// <item>Under <c>--ssl</c> or <c>--ssl-reqd</c> on a plaintext connection, <c>STLS</c> is
/// sent when <c>CAPA</c> advertised it. Not advertised, or <c>CAPA</c> refused:
/// <c>--ssl</c> carries on in plaintext, <c>--ssl-reqd</c> is exit 64
/// <c>STLS not supported.</c>. Answered other than <c>+OK</c>: <c>--ssl</c> carries on in
/// plaintext, <c>--ssl-reqd</c> is exit 64 <c>STARTTLS denied</c>. Answered <c>+OK</c>: the
/// TLS handshake through the injected <see cref="ITlsProvider" />, whose failure is returned
/// as it reported it, then <c>CAPA</c> again.</item>
/// <item>The server closing before a response is complete is exit 56; a line of 65536 bytes
/// is exit 100; a line holding a NUL byte is exit 8 <c>NUL byte in server response line</c>,
/// the line itself not reported (BL-1120); a command that cannot be written is exit 55
/// (<see cref="Pop3SendFailedException" />, BL-1252).</item>
/// <item>Once the session is open, a server response timeout, a line that is too long and a NUL byte still
/// send <c>QUIT</c> (STD-587); before that, and when the server closes, no failure above does. The response to
/// <c>QUIT</c> is read and whatever it says is ignored, as curl ignores it, and a <c>QUIT</c>
/// that cannot be sent is ignored too.</item>
/// </list>
/// </remarks>
internal sealed class Pop3Session(
    Pop3ControlChannel channel,
    ITlsProvider tlsProvider,
    ITransferContext context,
    bool implicitTls,
    ISaslAuthenticator? saslAuthenticator = null,
    ConnectionOpenedEvent? opened = null,
    Pop3KeptConnection? kept = null,
    bool resumesKept = false,
    Pop3ConnectPhaseLimit? connectPhase = null) : IAsyncDisposable
{
    private bool secure = implicitTls;

    private IConnection? securedConnection;

    /// <summary>
    /// Whether the body ended before its terminator was dealt with - the server closed or reset the
    /// connection, or the output refused a piece - after which curl sends no <c>QUIT</c>.
    /// </summary>
    private bool bodyCutOff;

    /// <summary>The <c>--max-filesize</c> limit, or <see langword="null" /> for none (0 is none).</summary>
    private readonly long? maxFileSize = context.MaxFileSize > 0 ? context.MaxFileSize : null;

    /// <summary>How many body bytes have been written.</summary>
    private long written;

    /// <summary>
    /// Gets the APOP timestamp the greeting carried, or <see langword="null" /> when it
    /// carried none (<see cref="Pop3ApopTimestamp" />).
    /// </summary>
    public string? ApopTimestamp { get; private set; }

    /// <summary>
    /// Gets the answer to the last <c>CAPA</c> sent, or <see langword="null" /> when it was
    /// refused or has not been sent.
    /// </summary>
    public Pop3Capabilities? Capabilities { get; private set; }

    /// <summary>
    /// Gets whether the session got as far as logging in, after which curl 8.21.0 ends a failed
    /// transfer with <c>shutting down connection</c> rather than <c>closing connection</c>
    /// (BL-552).
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>Gets the response lines holding a colon that curl counts in <c>%{num_headers}</c> (STD-324).</summary>
    public IReadOnlyList<KeyValuePair<string, string>> ColonResponseLines => channel.ColonResponseLines;

    /// <summary>Gets when the connect phase (greeting, capabilities, upgrade and login) ended, or <see langword="null" /> when this session ran none (STD-271).</summary>
    public long? ConnectPhaseEnded { get; private set; }

    /// <summary>Gets when the <c>STLS</c> handshake ended, or <see langword="null" /> when the session made none (STD-271).</summary>
    public long? UpgradeHandshakeEnded { get; private set; }

    /// <summary>Gets the certificates the upgrade handshake's server presented, leaf first, or none when the session made no upgrade (STD-320).</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> UpgradePeerCertificates { get; private set; } = [];
    /// <summary>
    /// Opens or resumes the session, lists or retrieves, and closes the session again with
    /// <c>QUIT</c> or, after a success, keeps the connection logged in for the next URL.
    /// </summary>
    /// <returns>
    /// A success carrying the body bytes written, or the failure that stopped the session.
    /// </returns>
    public async ValueTask<TransferResult> RunAsync()
    {
        if (Pop3LoginOptions.Read(context.Mail?.LoginOptions ?? context.Url.DecodedOptions, SaslMechanismPreference.SchemesOf(context)) is not { } loginOptions)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, Pop3SessionMessages.UrlMalformed);
        }

        (TransferResult result, bool sessionEndsNormally) = await OpenAndTransferAsync(loginOptions).ConfigureAwait(false);
        if (sessionEndsNormally && !bodyCutOff)
        {
            await QuitOrKeepAsync(result.ExitCode == CurlExitCode.Ok).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>
    /// Opens or resumes the session and transfers, turning every failure the session knows into its
    /// result. The flag is <see langword="true" /> only when the transfer ran, so the session still ends
    /// with <c>QUIT</c> or is kept.
    /// </summary>
    private async ValueTask<(TransferResult Result, bool SessionEndsNormally)> OpenAndTransferAsync(Pop3LoginOptions loginOptions)
    {
        try
        {
            if (await OpenOrResumeAsync(loginOptions).ConfigureAwait(false) is { } failure)
            {
                return (failure, false);
            }

            IsOpen = true;
            return (await TransferAsync().ConfigureAwait(false), true);
        }
        catch (Pop3ReplyMissingException missing)
        {
            // A server that closed its sending side once the session is open still gets QUIT (BL-7544).
            return (await FailAndQuitWhenOpenAsync(CurlExitCode.RecvError, missing.Message).ConfigureAwait(false), false);
        }
        catch (ServerResponseTimeoutException timedOut)
        {
            // curl's pingpong timeout (STD-439).
            return (await FailAndQuitWhenOpenAsync(CurlExitCode.OperationTimedOut, timedOut.Message).ConfigureAwait(false), false);
        }
        catch (InvalidDataException)
        {
            return (await FailAndQuitWhenOpenAsync(CurlExitCode.TooLarge, Pop3SessionMessages.ResponseLineTooLarge).ConfigureAwait(false), false);
        }
        catch (Pop3NulByteInLineException)
        {
            return (await FailAndQuitWhenOpenAsync(CurlExitCode.WeirdServerReply, Pop3SessionMessages.NulByteInLine).ConfigureAwait(false), false);
        }
        catch (Pop3SendFailedException failure)
        {
            // Nothing more is sent or read, not even QUIT (BL-1252).
            return (TransferResult.Failure(CurlExitCode.SendError, failure.Message), false);
        }
        catch (SaslAuthenticationFailedException failure)
        {
            return (FailSaslAuthentication(failure), false);
        }
    }

    /// <summary>
    /// The failure, after <c>QUIT</c> when the session is open: curl 8.24.0 still says goodbye after a NUL byte
    /// (STD-415), a response line that is too long, the server response timeout (STD-587) and a server that closed (BL-7544), but not during the opening.
    /// </summary>
    private async ValueTask<TransferResult> FailAndQuitWhenOpenAsync(CurlExitCode exitCode, string message)
    {
        if (IsOpen)
        {
            await QuitAsync().ConfigureAwait(false);
        }

        return TransferResult.Failure(exitCode, message);
    }

    private TransferResult FailSaslAuthentication(SaslAuthenticationFailedException failure)
    {
        // Nothing more is sent, not even QUIT, as curl's Schannel build does (BL-781).
        if (failure.InfoLine is { } infoLine)
        {
            context.Events.ReportInfo(infoLine);
        }

        return TransferResult.Failure(failure.ExitCode, failure.Message);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (securedConnection is not null)
        {
            await securedConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads the greeting, asks for the capabilities, upgrades as <c>--ssl</c> asks, and logs
    /// in (<see cref="Pop3Login" />).
    /// </summary>
    private async ValueTask<TransferResult?> OpenAsync(Pop3LoginOptions loginOptions)
    {
        Pop3Response greeting = await channel.ReadResponseAsync().ConfigureAwait(false);
        if (!greeting.IsOk)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, Pop3SessionMessages.UnexpectedResponse);
        }

        Pop3DiagnosticLogLines.GreetingReceived(context.DiagnosticLog);
        ApopTimestamp = Pop3ApopTimestamp.Read(greeting.Line);
        TransferResult? failure = await ReadCapabilitiesAsync().ConfigureAwait(false)
            ?? await new Pop3Login(channel, saslAuthenticator, context)
                .LogInAsync(loginOptions, Capabilities, ApopTimestamp)
                .ConfigureAwait(false);
        ConnectPhaseEnded = context.TimeProvider.GetTimestamp();
        return failure;
    }

    /// <summary>
    /// Sends <c>CAPA</c> and, on a plaintext connection under <c>--ssl</c> or
    /// <c>--ssl-reqd</c>, upgrades as its answer allows.
    /// </summary>
    private async ValueTask<TransferResult?> ReadCapabilitiesAsync()
    {
        await channel.SendAsync("CAPA").ConfigureAwait(false);
        Capabilities = await channel.ReadCapabilitiesAsync().ConfigureAwait(false);
        Pop3DiagnosticLogLines.CapabilitiesRead(context.DiagnosticLog, Capabilities);
        if (secure || context.SslLevel == TransportSecurityLevel.None)
        {
            return null;
        }

        if (Capabilities is not { AdvertisesStls: true })
        {
            return context.SslLevel == TransportSecurityLevel.Try
                ? null
                : TransferResult.Failure(CurlExitCode.UseSslFailed, Pop3SessionMessages.StlsNotSupported);
        }

        return await StartTlsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Sends <c>STLS</c> and upgrades on its <c>+OK</c>; any other answer carries on in
    /// plaintext under <c>--ssl</c> and is exit 64 under <c>--ssl-reqd</c>. A response with
    /// more bytes pipelined behind it is exit 8 whatever it says, and nothing more is sent, as
    /// curl 8.21.0 forbids pipelining there (upstream test982, BL-1985).
    /// </summary>
    private async ValueTask<TransferResult?> StartTlsAsync()
    {
        await channel.SendAsync("STLS").ConfigureAwait(false);
        Pop3Response stls = await channel.ReadResponseAsync().ConfigureAwait(false);
        if (channel.HasBufferedBytes)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, Pop3SessionMessages.WeirdServerReply);
        }

        if (stls.IsOk)
        {
            return await UpgradeAsync().ConfigureAwait(false);
        }

        return context.SslLevel == TransportSecurityLevel.Try
            ? null
            : TransferResult.Failure(CurlExitCode.UseSslFailed, Pop3SessionMessages.StartTlsDenied);
    }

    /// <summary>
    /// Runs the TLS handshake over the connection, reporting it to the transfer's events, and
    /// asks for the capabilities again over the secured one; a failed handshake ends the
    /// session with its exit code and no <c>QUIT</c>. A completed one reports the connect's
    /// <c>Established connection</c> line again, as curl 8.21.0 writes it a second time
    /// between <c>+OK Begin TLS negotiation</c> and the second <c>CAPA</c> (measured, BL-1084).
    /// </summary>
    private async ValueTask<TransferResult?> UpgradeAsync()
    {
        ConnectResult secured = await tlsProvider
            .AuthenticateAsClientAsync(channel.Connection, context.Url.IdnHost, context.Events, channel.CancellationToken)
            .ConfigureAwait(false);
        if (secured.Connection is not { } connection)
        {
            return TransferResult.Failure(secured.ExitCode, secured.ErrorMessage!) with
            {
                IsErrorMessageEchoed = secured.IsErrorMessageEchoed,
                // A refused certificate's chain is still %{certs} (STD-529, ADR-1713).
                Report = secured.PeerCertificates.Count > 0 ? new TransferReport { PeerCertificates = secured.PeerCertificates } : null,
            };
        }

        if (opened is not null)
        {
            context.Events.ReportConnectionOpened(opened);
        }

        UpgradeHandshakeEnded = context.TimeProvider.GetTimestamp();
        UpgradePeerCertificates = secured.PeerCertificates;
        securedConnection = connection;
        channel.SwitchTo(connection);
        secure = true;
        Pop3DiagnosticLogLines.TlsUpgraded(context.DiagnosticLog);
        return await ReadCapabilitiesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the command <see cref="Pop3Command" /> chooses and, when its answer has a body,
    /// writes the body to <see cref="ITransferContext.Output" />.
    /// </summary>
    private async ValueTask<TransferResult> TransferAsync()
    {
        if (Pop3Command.Choose(context) is not { } command)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, Pop3SessionMessages.UrlMalformed);
        }

        await channel.SendAsync(command.Line).ConfigureAwait(false);
        context.Progress.ReportCountersReset();
        Pop3Response response = await channel.ReadResponseAsync().ConfigureAwait(false);
        if (!response.IsOk)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, Pop3SessionMessages.WeirdServerReply);
        }

        return command.WritesBody ? await ReceiveBodyAsync().ConfigureAwait(false) : TransferResult.Success(0);
    }

    /// <summary>
    /// Writes the body chunk by chunk through a <see cref="Pop3BodyDecoder" /> until a chunk
    /// ends with the terminator; the server closing the connection first is exit 18, after
    /// writing what it had, and sends no <c>QUIT</c>; a read that fails, as a TCP
    /// reset does, ends it with exit 56 and no <c>QUIT</c> (STD-412). Each piece the decoder lets
    /// go of is reported as data received just before it is written, as curl's
    /// <c>--trace</c> shows it (BL-552). A piece that runs past <c>--max-filesize</c> ends the
    /// body with exit 63, and one the output refuses with exit 23 (<see cref="WritePiecesAsync" />).
    /// </summary>
    /// <returns>A success carrying how many body bytes were written, exit 63 or exit 23.</returns>
    private async ValueTask<TransferResult> ReceiveBodyAsync()
    {
        context.Progress.ReportDataPhaseBegan();
        var decoder = new Pop3BodyDecoder();
        var pieces = new Pop3BodyPieces();
        bool ended = false;
        while (!ended)
        {
            ReadOnlyMemory<byte> chunk;
            try
            {
                chunk = await channel.ReadChunkAsync().ConfigureAwait(false);
            }
            catch (Pop3ReceiveFailedException failure)
            {
                // The connection is broken, as a TCP reset leaves it: nothing more is sent, not even QUIT (STD-412).
                bodyCutOff = true;
                return TransferResult.Failure(CurlExitCode.RecvError, failure.Message, written);
            }

            if (chunk.IsEmpty)
            {
                // curl 8.24.0 reports the end of the data before the terminator as exit 18.
                bodyCutOff = true;
                return TransferResult.Failure(CurlExitCode.PartialFile, Pop3SessionMessages.BodyEndedBeforeEndMarker, written);
            }

            ended = decoder.Decode(chunk.Span, pieces);
            TransferResult? stopped = await WritePiecesAsync(pieces).ConfigureAwait(false);
            pieces.Clear();
            context.Progress.ReportDownloaded(written, null);
            if (stopped is not null)
            {
                return stopped;
            }
        }

        context.Progress.ReportControlPhaseBegan();
        return TransferResult.Success(written);
    }

    /// <summary>
    /// Reports and writes each piece, cutting the one that runs past <c>--max-filesize</c> to
    /// the bytes left under it and stopping there, as curl 8.21.0's <c>cw_download_write</c>
    /// does: the whole piece is still reported as received, and a body exactly at the limit
    /// is not cut (BL-1291). A piece the output refuses, as when <c>-o</c> names a file that cannot
    /// be created, is exit 23 and sends no <c>QUIT</c>, as curl 8.24.0 does (STD-547).
    /// </summary>
    /// <returns><see langword="null" /> to read on, or the exit 63 or exit 23 failure.</returns>
    private async ValueTask<TransferResult?> WritePiecesAsync(Pop3BodyPieces pieces)
    {
        for (int index = 0; index < pieces.Count; index++)
        {
            ReadOnlyMemory<byte> piece = pieces[index];
            context.Events.ReportDataReceived(piece.Span);
            int allowed = maxFileSize is { } max ? (int)Math.Min(piece.Length, max - written) : piece.Length;
            try
            {
                await context.Output.WriteAsync(piece[..allowed], context.CancellationToken).ConfigureAwait(false);
            }
            catch (IOException exception)
            {
                bodyCutOff = true;
                int accepted = exception is OutputWriteFailedException failed ? failed.BytesAccepted : 0;
                return TransferResult.Failure(CurlExitCode.WriteError, Pop3SessionMessages.OutputWriteFailed(allowed, accepted), written);
            }

            written += allowed;
            if (allowed < piece.Length)
            {
                return TransferResult.Failure(CurlExitCode.FilesizeExceeded, Pop3SessionMessages.MaxFileSizeExceeded(maxFileSize!.Value, written), written);
            }
        }

        return null;
    }

    /// <summary>
    /// Opens and logs in on a new connection; on one a previous URL left logged in, carries on,
    /// sending no <c>QUIT</c> at exit unless this transfer leaves it intact too (BL-3167).
    /// </summary>
    private async ValueTask<TransferResult?> OpenOrResumeAsync(Pop3LoginOptions loginOptions)
    {
        if (resumesKept)
        {
            kept!.QuitsOnShutDown = false;
            return null;
        }

        return connectPhase is null
            ? await OpenAsync(loginOptions).ConfigureAwait(false)
            : await OpenWithinConnectPhaseAsync(loginOptions, connectPhase).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens and logs in with every send and read on <paramref name="limit" />'s token, so a
    /// server that never greets or never answers ends the transfer at <c>--connect-timeout</c>
    /// with exit 28, as curl 8.22.0 does (BL-3532).
    /// </summary>
    private async ValueTask<TransferResult?> OpenWithinConnectPhaseAsync(Pop3LoginOptions loginOptions, Pop3ConnectPhaseLimit limit)
    {
        channel.CancellationToken = limit.Token;
        try
        {
            return await OpenAsync(loginOptions).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.HasPassed)
        {
            return limit.Failure();
        }
        finally
        {
            channel.CancellationToken = context.CancellationToken;
        }
    }

    /// <summary>
    /// Hands the connection back to the run's connection cache for the next URL when
    /// <paramref name="keeps" /> is set, instead of sending <c>QUIT</c>, as curl keeps a
    /// connection its <c>pop3_done</c> leaves valid (BL-3167); otherwise, or when the connection
    /// cannot be kept, sends <c>QUIT</c>. Only a pooled connection the session still talks on,
    /// not one <c>STLS</c> replaced, can be kept.
    /// </summary>
    private async ValueTask QuitOrKeepAsync(bool keeps)
    {
        if (keeps && securedConnection is null && kept is not null && kept.TryKeep())
        {
            return;
        }

        await QuitAsync().ConfigureAwait(false);
    }

    private async ValueTask QuitAsync()
    {
        channel.StopReporting();
        await channel.RunShutdownBoundedAsync(ExchangeQuitAsync).ConfigureAwait(false);
    }

    private async ValueTask ExchangeQuitAsync()
    {
        try
        {
            await channel.SendAsync("QUIT").ConfigureAwait(false);
            await channel.ReadResponseAsync().ConfigureAwait(false);
        }
        catch (Pop3ReplyMissingException)
        {
        }
        catch (InvalidDataException)
        {
        }
        catch (Pop3SendFailedException)
        {
        }
        catch (Pop3NulByteInLineException)
        {
        }
    }
}

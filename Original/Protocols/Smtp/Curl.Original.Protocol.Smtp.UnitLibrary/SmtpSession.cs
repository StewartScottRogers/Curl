using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// One SMTP conversation on an open connection: the greeting, <c>EHLO</c> (or <c>HELO</c>),
/// the <c>STARTTLS</c> upgrade <c>--ssl</c> and <c>--ssl-reqd</c> ask for, and <c>QUIT</c>,
/// each step and each failure's exit code measured on curl 8.21.0 with
/// <c>Record-CurlExchange.ps1 -Smtp</c> (BL-540).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>A greeting that is not 2xx is exit 8, <c>Got unexpected smtp-server response: 554</c>.</item>
/// <item>A refused <c>EHLO</c> falls back to <c>HELO</c> with the same domain, except under
/// <c>--ssl-reqd</c> before TLS, which is exit 9, <c>Remote access denied: 502</c>. A refused
/// <c>HELO</c> is exit 9 too. A session greeted with <c>HELO</c> never upgrades.</item>
/// <item>Under <c>--ssl</c> or <c>--ssl-reqd</c> on a plaintext connection, <c>STARTTLS</c>
/// is sent when a line of the <c>EHLO</c> reply starts, after its code, with <c>STARTTLS</c>
/// in any case. Not advertised: <c>--ssl</c> carries on in plaintext, <c>--ssl-reqd</c> is
/// exit 64 <c>STARTTLS not supported.</c>. Answered other than 220: <c>--ssl</c> carries on
/// in plaintext without a second <c>EHLO</c>, <c>--ssl-reqd</c> is exit 64
/// <c>STARTTLS denied, code 454</c>. Answered 220: the TLS handshake through the injected
/// <see cref="ITlsProvider" />, whose failure is returned as it reported it, then
/// <c>EHLO</c> again.</item>
/// <item>The server closing before a reply is complete is exit 56; a reply line of 65536
/// bytes is exit 100; a reply line holding a NUL byte is exit 8
/// <c>NUL byte in server response line</c>, the line unreported (BL-1121); a command that
/// cannot be written is exit 55 (<see cref="SmtpSendFailedException" />, BL-1243).</item>
/// <item>Once the session is open, a server response timeout, a reply line that is too long and a NUL byte
/// still send <c>QUIT</c>, and so does <c>-m</c> passing while the end-of-data reply is awaited (STD-587); a
/// failure before that and <c>-m</c> elsewhere send none. A server that closes once the session is open is sent
/// <c>QUIT</c> too (BL-7544). <c>QUIT</c>'s reply is read
/// and whatever it says is ignored, as curl ignores it.</item>
/// <item>Given an <see cref="ISaslAuthenticator" />, a session opened with <c>EHLO</c>
/// authenticates through <see cref="SmtpSaslAuthentication" /> before anything else
/// (BL-541); one greeted with <c>HELO</c> never does.</item>
/// <item>With <c>-T</c> and at least one <c>--mail-rcpt</c>, the open session sends the
/// message through <see cref="SmtpMailTransaction" /> (BL-542). Otherwise it sends
/// <c>VRFY</c>, <c>EXPN</c>, <c>HELP</c> or the <c>-X</c> command through
/// <see cref="SmtpCommandTransfer" /> (BL-543).</item>
/// <item>Given a <see cref="SmtpKeptConnection" /> a previous URL left greeted, the session
/// skips the greeting, <c>EHLO</c> and <c>AUTH</c> and carries on with its envelope; a
/// success on a connection <c>STARTTLS</c> did not replace keeps it for the next URL instead
/// of sending <c>QUIT</c> (BL-3181).</item>
/// </list>
/// </remarks>
internal sealed class SmtpSession(
    SmtpControlChannel channel,
    ITlsProvider tlsProvider,
    ISaslAuthenticator? saslAuthenticator,
    ITransferContext context,
    string domain,
    bool implicitTls,
    SmtpCommandLineText commandLineText,
    ConnectionOpenedEvent? opened,
    SmtpKeptConnection kept,
    SmtpConnectPhaseLimit connectPhase) : IAsyncDisposable
{
    /// <summary>Gets whether a message sent has each bare line feed converted to CRLF (<c>--crlf</c>, or <c>-B</c> off Windows).</summary>
    public bool ConvertsUploadLineEndings { get; init; }

    private const int StartTlsAccepted = 220;

    private const string StartTlsKeyword = "STARTTLS";

    private const string SmtpUtf8Keyword = "SMTPUTF8";

    private const string SizeKeyword = "SIZE";

    private bool secure = implicitTls;

    /// <summary>Whether an <c>AUTH</c> exchange succeeded, so <c>--mail-auth</c> is sent.</summary>
    private bool authenticated;

    private IConnection? securedConnection;

    /// <summary>The reply to the last accepted <c>EHLO</c>; <see langword="null" /> once greeted with <c>HELO</c>.</summary>
    private SmtpReply? capabilities;

    /// <summary>Gets when the connect phase (greeting, capabilities, upgrade and login) ended, or <see langword="null" /> when this session ran none (STD-271).</summary>
    public long? ConnectPhaseEnded { get; private set; }

    /// <summary>Gets when the <c>STARTTLS</c> handshake ended, or <see langword="null" /> when the session made none (STD-271).</summary>
    public long? UpgradeHandshakeEnded { get; private set; }

    /// <summary>Gets the certificates the upgrade handshake's server presented, leaf first, or none when the session made no upgrade (STD-320).</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> UpgradePeerCertificates { get; private set; } = [];
    /// <summary>
    /// Opens the session, authenticates, sends the message when there is one or the commands
    /// when there is not, and closes it with <c>QUIT</c>.
    /// </summary>
    /// <returns>A success, or the failure that stopped the session or its message.</returns>
    public async ValueTask<TransferResult> RunAsync()
    {
        try
        {
            if (await OpenOrResumeAsync().ConfigureAwait(false) is { } failure)
            {
                return failure;
            }

            channel.IsSessionOpen = true;
        }
        catch (SmtpReplyMissingException missing)
        {
            // The report keeps the last complete reply's code, the greeting's 220 when the server closed before EHLO's (STD-414);
            // part of a reply makes it 000 (STD-582).
            return TransferResult.Failure(CurlExitCode.RecvError, missing.Message) with { Report = new TransferReport { ResponseCode = channel.IsReplyUnfinished ? 0 : channel.LastReplyCode } };
        }
        catch (ServerResponseTimeoutException timedOut)
        {
            // curl's pingpong timeout in the connect phase: no QUIT, and the response code curl 8.24.0 keeps (STD-514, STD-580).
            return TransferResult.Failure(CurlExitCode.OperationTimedOut, timedOut.Message) with { Report = new TransferReport { ResponseCode = channel.ReplyCodeKeptByTimeout } };
        }
        catch (SmtpNulByteInReplyException)
        {
            // The report keeps the last complete reply's code, the greeting's 220 for a NUL in EHLO's (STD-469).
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, SmtpSessionMessages.NulByteInResponseLine) with { Report = new TransferReport { ResponseCode = channel.LastReplyCode } };
        }
        catch (InvalidDataException)
        {
            return TransferResult.Failure(CurlExitCode.TooLarge, SmtpSessionMessages.ReplyLineTooLarge);
        }
        catch (SmtpSendFailedException failure)
        {
            return TransferResult.Failure(CurlExitCode.SendError, failure.Message);
        }
        catch (SaslAuthenticationFailedException failure)
        {
            // Nothing more is sent, not even QUIT, as curl's Schannel build does (BL-781).
            if (failure.InfoLine is { } infoLine)
            {
                context.Events.ReportInfo(infoLine);
            }

            // The report keeps the last reply's code, the 334 challenge for a failed exchange (STD-470), and
            // curl's exit 94 is its strerror text, which no failf echoes to -v.
            return TransferResult.Failure(failure.ExitCode, failure.Message)
                with
            {
                Report = new TransferReport { ResponseCode = channel.LastReplyCode },
                IsErrorMessageEchoed = failure.ExitCode == CurlExitCode.AuthError,
            };
        }

        channel.Trace.PerformStarts();
        return await SendMailOrCommandsAsync().ConfigureAwait(false);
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
    /// Sends the message when there is an upload and a recipient, and the commands
    /// otherwise, as curl chooses between them.
    /// </summary>
    private ValueTask<TransferResult> SendMailOrCommandsAsync()
    {
        if (context.Upload is { } upload && context.Mail is { Recipients.Count: > 0 } mail)
        {
            var extensions = new SmtpMailExtensions(authenticated, Advertises(SizeKeyword), Advertises(SmtpUtf8Keyword));
            var transaction = new SmtpMailTransaction(channel, context, extensions, commandLineText) { ConvertsLineEndings = ConvertsUploadLineEndings };
            return transaction.SendAsync(upload, mail);
        }

        return new SmtpCommandTransfer(channel, context, Advertises(SmtpUtf8Keyword), commandLineText).SendAsync(context.Mail ?? new MailRequestOptions());
    }

    /// <summary>Whether the last accepted <c>EHLO</c> advertised <paramref name="keyword" />; never after <c>HELO</c>.</summary>
    private bool Advertises(string keyword) => capabilities?.Advertises(keyword) == true;

    /// <summary>
    /// On a connection a previous URL kept (its <see cref="SmtpKeptConnection.QuitsOnShutDown" />
    /// set), takes back the greeting's capabilities and login and sends nothing, clearing the flag
    /// so a failure here sends no <c>QUIT</c> at exit; otherwise opens and authenticates, and
    /// records both on the kept connection for a later URL (BL-3181).
    /// </summary>
    private async ValueTask<TransferResult?> OpenOrResumeAsync()
    {
        if (kept.QuitsOnShutDown)
        {
            kept.QuitsOnShutDown = false;
            capabilities = kept.Capabilities;
            authenticated = kept.IsAuthenticated;
            channel.KeptConnection = kept;
            return null;
        }

        TransferResult? failure = await OpenAndAuthenticateAsync().ConfigureAwait(false);
        kept.Capabilities = capabilities;
        kept.IsAuthenticated = authenticated;
        channel.KeptConnection = kept;

        return failure;
    }

    private async ValueTask<TransferResult?> AuthenticateAsync()
    {
        if (saslAuthenticator is null || capabilities is not { } ehlo)
        {
            return null;
        }

        var authentication = new SmtpSaslAuthentication(channel, saslAuthenticator, context);
        TransferResult? failure = await authentication.AuthenticateAsync(ehlo).ConfigureAwait(false);
        authenticated = authentication.IsAuthenticated;
        return failure;
    }

    /// <summary>
    /// Opens and authenticates with every send and read on the connect phase's token, so a
    /// server that never greets or never answers ends the transfer at <c>--connect-timeout</c>
    /// with exit 28, as curl 8.22.0 does (BL-3532).
    /// </summary>
    private async ValueTask<TransferResult?> OpenAndAuthenticateAsync()
    {
        channel.CancellationToken = connectPhase.Token;
        try
        {
            TransferResult? failure = await OpenAsync().ConfigureAwait(false) ?? await AuthenticateAsync().ConfigureAwait(false);
            ConnectPhaseEnded = context.TimeProvider.GetTimestamp();
            return failure;
        }
        catch (OperationCanceledException) when (connectPhase.HasPassed)
        {
            return connectPhase.Failure() with { Report = new TransferReport { ResponseCode = channel.ReplyCodeKeptByTimeout } };
        }
        finally
        {
            channel.CancellationToken = context.CancellationToken;
        }
    }

    private async ValueTask<TransferResult?> OpenAsync()
    {
        channel.Trace.Enter("SERVERGREET");
        SmtpReply greeting = await ReadReplyAsync().ConfigureAwait(false);
        if (!greeting.IsCompletion)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, SmtpSessionMessages.UnexpectedResponse(greeting.Code))
                with
            { Report = new TransferReport { ResponseCode = greeting.Code } };
        }

        SmtpDiagnosticLogLines.GreetingReceived(context.DiagnosticLog, greeting.Code);
        return await GreetAsync().ConfigureAwait(false);
    }

    private async ValueTask<TransferResult?> GreetAsync()
    {
        SmtpReply ehlo = await ExchangeAsync("EHLO " + domain, "EHLO").ConfigureAwait(false);
        capabilities = ehlo.IsCompletion ? ehlo : null;
        if (ehlo.IsCompletion)
        {
            return await SecureAsync(ehlo).ConfigureAwait(false);
        }

        return context.SslLevel == TransportSecurityLevel.Required && !secure
            ? RefusedWithCode(ehlo.Code)
            : await HeloAsync().ConfigureAwait(false);
    }

    private async ValueTask<TransferResult?> HeloAsync()
    {
        SmtpReply helo = await ExchangeAsync("HELO " + domain, "HELO").ConfigureAwait(false);
        return helo.IsCompletion
            ? null
            : RefusedWithCode(helo.Code);
    }

    /// <summary>The exit 9 for a refused greeting command, reporting the refusing reply's code (CGR-219).</summary>
    private static TransferResult RefusedWithCode(int code) =>
        TransferResult.Failure(CurlExitCode.RemoteAccessDenied, SmtpSessionMessages.RemoteAccessDenied(code))
        with
        { Report = new TransferReport { ResponseCode = code } };

    private async ValueTask<TransferResult?> SecureAsync(SmtpReply ehlo)
    {
        if (secure || context.SslLevel == TransportSecurityLevel.None)
        {
            return null;
        }

        if (!ehlo.Advertises(StartTlsKeyword))
        {
            return context.SslLevel == TransportSecurityLevel.Try
                ? null
                : TransferResult.Failure(CurlExitCode.UseSslFailed, SmtpSessionMessages.StartTlsNotSupported)
                with
                { Report = new TransferReport { ResponseCode = ehlo.Code } };
        }

        return await StartTlsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Sends <c>STARTTLS</c> and upgrades on its 220; any other answer carries on in
    /// plaintext under <c>--ssl</c> and is exit 64 under <c>--ssl-reqd</c>. A reply with more
    /// bytes pipelined behind it is exit 8 whatever its code, and nothing more is sent, as
    /// curl 8.21.0 forbids pipelining there (upstream test980, BL-1985).
    /// </summary>
    private async ValueTask<TransferResult?> StartTlsAsync()
    {
        SmtpReply startTls = await ExchangeAsync(StartTlsKeyword, StartTlsKeyword).ConfigureAwait(false);
        if (channel.HasBufferedBytes)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, SmtpSessionMessages.WeirdServerReply)
                with
            { Report = new TransferReport { ResponseCode = startTls.Code } };
        }

        if (startTls.Code == StartTlsAccepted)
        {
            return await UpgradeAsync().ConfigureAwait(false);
        }

        return context.SslLevel == TransportSecurityLevel.Try
            ? null
            : TransferResult.Failure(CurlExitCode.UseSslFailed, SmtpSessionMessages.StartTlsDenied(startTls.Code))
                with
            { Report = new TransferReport { ResponseCode = startTls.Code } };
    }

    /// <summary>
    /// Runs the TLS handshake over the connection, reporting it to the transfer's events, and
    /// greets again over the secured one; a failed handshake ends the session with its exit
    /// code and no <c>QUIT</c>. A completed one reports the connect's
    /// <c>Established connection</c> line again, as curl 8.21.0 writes it a second time
    /// between <c>220 Ready to start TLS</c> and the second <c>EHLO</c> (measured, BL-1058).
    /// </summary>
    private async ValueTask<TransferResult?> UpgradeAsync()
    {
        channel.Trace.Enter("UPGRADETLS");
        channel.IsSecuringConnection = true;
        ConnectResult secured = await tlsProvider
            .AuthenticateAsClientAsync(channel.Connection, context.Url.IdnHost, context.Events, channel.CancellationToken)
            .ConfigureAwait(false);
        // A refused certificate's failure lists what the server sent too (STD-529, ADR-1713).
        UpgradePeerCertificates = secured.PeerCertificates;
        if (secured.Connection is not { } connection)
        {
            return TransferResult.Failure(secured.ExitCode, secured.ErrorMessage!)
                with
            { Report = new TransferReport { ResponseCode = StartTlsAccepted }, IsErrorMessageEchoed = secured.IsErrorMessageEchoed };
        }

        if (opened is not null)
        {
            context.Events.ReportConnectionOpened(opened);
        }

        UpgradeHandshakeEnded = context.TimeProvider.GetTimestamp();
        securedConnection = connection;
        channel.SwitchTo(connection);
        secure = true;
        SmtpDiagnosticLogLines.TlsUpgraded(context.DiagnosticLog);
        return await GreetAsync().ConfigureAwait(false);
    }

    /// <summary>Sends <paramref name="command" />, which puts curl's state machine in <paramref name="state" />, and reads its reply.</summary>
    private async ValueTask<SmtpReply> ExchangeAsync(string command, string state)
    {
        await channel.SendAsync(command).ConfigureAwait(false);
        channel.Trace.Enter(state);
        return await ReadReplyAsync().ConfigureAwait(false);
    }

    private async ValueTask<SmtpReply> ReadReplyAsync() =>
        await channel.ReadReplyAsync().ConfigureAwait(false) ?? throw new SmtpReplyMissingException(channel.LastReadFailure);
}

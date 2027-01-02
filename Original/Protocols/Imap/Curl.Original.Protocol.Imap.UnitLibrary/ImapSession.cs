using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// One IMAP conversation on an open connection: the greeting, <c>CAPABILITY</c>, the
/// <c>STARTTLS</c> upgrade <c>--ssl</c> and <c>--ssl-reqd</c> ask for, the <c>SELECT</c> and
/// <c>FETCH</c> of the message the URL names, and <c>LOGOUT</c>, each step and each
/// failure's exit code measured on curl 8.21.0 with <c>Record-CurlExchange.ps1 -Imap</c> and
/// read in its <c>lib/imap.c</c> (BL-553, BL-555, BL-556, BL-557).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>A greeting that is neither <c>* OK</c> nor <c>* PREAUTH</c> (case-sensitive) is exit
/// 8, <c>Got unexpected imap-server response</c>. Either way <c>CAPABILITY</c> follows; the
/// capabilities a greeting carries are not read.</item>
/// <item>A capability is a word, in any case, of an untagged <c>CAPABILITY</c> response,
/// literals included. Under <c>--ssl</c> or <c>--ssl-reqd</c> on a plaintext connection,
/// <c>STARTTLS</c> is sent when <c>CAPABILITY</c> was answered <c>OK</c>, advertised
/// <c>STARTTLS</c> and the greeting was not <c>PREAUTH</c>. Otherwise <c>--ssl</c> carries on
/// in plaintext and <c>--ssl-reqd</c> is exit 64 <c>STARTTLS not available.</c>.</item>
/// <item><c>STARTTLS</c>'s tagged answer followed in the same read by more bytes is exit 8,
/// <c>Weird server reply</c>. Answered other than <c>OK</c>: <c>--ssl</c> carries on in
/// plaintext, <c>--ssl-reqd</c> is exit 64 <c>STARTTLS denied</c>. Answered <c>OK</c>: the
/// TLS handshake through the injected <see cref="ITlsProvider" />, whose failure is returned
/// as it reported it, then <c>CAPABILITY</c> again.</item>
/// <item>A continuation, or a NUL byte in a line, is exit 8; the server closing before a
/// response is complete is exit 56; a response line of 65536 bytes is exit 100. A NUL byte\r\n/// once the connect phase is over still sends <c>LOGOUT</c>, as curl 8.23.0 does (STD-415).</item>
/// <item>Then, unless the greeting was <c>PREAUTH</c>, the login
/// <see cref="ImapAuthentication" /> describes, reading the capabilities <c>SASL-IR</c>,
/// <c>LOGINDISABLED</c> and <c>AUTH=&lt;mech&gt;</c> in any case; login options curl rejects
/// (<see cref="ImapLoginOptions" />) are exit 3 before the greeting is read.</item>
/// <item>Once the session is open, a server response timeout, a response line that is too long and a NUL byte
/// still send <c>LOGOUT</c>, and so does <c>-m</c> passing while a <c>FETCH</c> or <c>APPEND</c> completion is
/// awaited (STD-587); a failure before that, a server that closes and <c>-m</c> elsewhere send none.
/// <c>LOGOUT</c>'s response is read and whatever it says, or the server hanging up, is ignored.</item>
/// <item>Once the session is open, the URL's path is read as <see cref="ImapUrlPath" />
/// describes; a malformed one is exit 3. A mailbox with a <c>UID</c> or <c>MAILINDEX</c>
/// sends <c>SELECT</c> (the name as <see cref="ImapQuoting" /> writes it), then
/// <c>UID FETCH uid BODY[section]&lt;partial&gt;</c> or <c>FETCH index ...</c>. <c>SELECT</c>
/// answered other than <c>OK</c> is exit 67 <c>Select failed</c>; a numeric URL
/// <c>UIDVALIDITY</c> other than the one <c>SELECT</c> reported is exit 78 <c>Mailbox
/// UIDVALIDITY has changed</c>; <c>FETCH</c> completing before an untagged <c>FETCH</c> is
/// exit 78, and an untagged <c>FETCH</c> with no <c>{n}</c> exit 8. The literal's n bytes are
/// written to the output as they arrive; its completion other than <c>OK</c> is then exit
/// 8. Each of these sends <c>LOGOUT</c> first. The server closing inside the literal (exit
/// 18) or the output failing (exit 23) ends the transfer with no <c>LOGOUT</c>.</item>
/// <item>A <c>-X</c> command is percent-decoded; one decoding to a control byte is exit 3.
/// A mailbox with a <c>-X</c> command or a non-empty query (and no <c>UID</c> or
/// <c>MAILINDEX</c>) is selected as above, then the command, or <c>SEARCH</c> and the decoded
/// query, is sent; with no mailbox the command is sent at once, and with neither
/// <c>LIST "mailbox" *</c>. The untagged responses <see cref="ImapListedResponses" /> names
/// are written to the output as they arrive; completion other than <c>OK</c> is exit 21 after
/// <c>LOGOUT</c> (BL-556).</item>
/// <item>A <c>-T</c> upload, whatever the path's parameters or <c>-X</c> say, is appended to
/// the mailbox as <see cref="ImapAppend" /> describes, then <c>LOGOUT</c> is sent whatever
/// became of it (BL-557).</item>
/// <item>The <c>FETCH</c> literal and the listed responses are body bytes, which meet
/// <c>-I</c> and <c>--max-filesize</c> as curl 8.21.0's <c>cw_download_write</c> does
/// (BL-1311): under <c>-I</c> the first of them is exit 8 <c>Weird server reply</c> with
/// nothing written; past the limit the bytes left under it are written and the transfer is
/// exit 63. Either ends with <c>shutting down connection</c>; a listing sends <c>LOGOUT</c>
/// first and a <c>FETCH</c> does only when its completion had not arrived with the literal
/// (measured 2026-10-03, CGR-233 2026-10-28).</item>
/// </list>
/// </remarks>
internal sealed class ImapSession(
    ImapControlChannel channel,
    ITlsProvider tlsProvider,
    ISaslAuthenticator? saslAuthenticator,
    ITransferContext context,
    bool implicitTls,
    ConnectionOpenedEvent? opened,
    ImapKeptConnection kept,
    ImapConnectPhaseLimit connectPhase,
    bool resumesKept = false) : IAsyncDisposable
{
    /// <summary>Gets whether <c>-B</c> asks for an upload's line endings to be converted, as it does off Windows.</summary>
    public bool ConvertsAsciiUploads { get; init; }

    private const string CapabilityCommand = "CAPABILITY";

    private const string StartTlsCommand = "STARTTLS";

    private const string AuthCapabilityPrefix = "AUTH=";

    private static readonly char[] WordSeparators = [' ', '\t', '\r', '\n'];

    private readonly HashSet<string> capabilities = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The SASL mechanisms the last <c>CAPABILITY</c> advertised, as curl resets them each time.</summary>
    private readonly List<string> offeredMechanisms = [];

    private bool secure = implicitTls;

    private bool preauthenticated;

    private IConnection? securedConnection;

    /// <summary>The connection the session started on, which only it can be kept as (BL-1987).</summary>
    private readonly IConnection originalConnection = channel.Connection;

    /// <summary>The mailbox selected on the connection, as curl's <c>imapc->mailbox</c> remembers it.</summary>
    private string? selectedMailbox = resumesKept ? kept.SelectedMailbox : null;

    /// <summary>The UIDVALIDITY the selecting <c>SELECT</c> reported, as curl's <c>mb_uidvalidity</c>.</summary>
    private uint? selectedUidValidity = resumesKept ? kept.SelectedUidValidity : null;

    /// <summary>The <c>--max-filesize</c> limit, or <see langword="null" /> for none (0 is none).</summary>
    private readonly long? maxFileSize = context.MaxFileSize > 0 ? context.MaxFileSize : null;

    /// <summary>
    /// Gets how far the session got, which decides the line <c>-v</c> ends a failed transfer
    /// with (BL-559).
    /// </summary>
    public ImapSessionPhase Phase { get; private set; }

    /// <summary>Gets when the connect phase (greeting, capabilities, upgrade and login) ended, or <see langword="null" /> when this session ran none (STD-271).</summary>
    public long? ConnectPhaseEnded { get; private set; }

    /// <summary>Gets when the <c>STARTTLS</c> handshake ended, or <see langword="null" /> when the session made none (STD-271).</summary>
    public long? UpgradeHandshakeEnded { get; private set; }

    /// <summary>Gets the certificates the upgrade handshake's server presented, leaf first, or none when the session made no upgrade (STD-320).</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> UpgradePeerCertificates { get; private set; } = [];

    /// <summary>
    /// Opens the session, logs in, fetches, lists, searches or sends the <c>-X</c> command as
    /// the URL asks, and closes the session again with <c>LOGOUT</c>. Login options curl rejects are exit 3
    /// before anything is read or sent.
    /// </summary>
    /// <returns>A success, or the failure that stopped the session.</returns>
    public ValueTask<TransferResult> RunAsync() => RunCatchingAsync(OpenAndPerformAsync);

    /// <summary>
    /// Runs only the connect phase, as curl 8.22.0's <c>imap_connect</c> does for
    /// <c>CURLOPT_CONNECT_ONLY</c> (BL-2706): the greeting, <c>CAPABILITY</c>, <c>STARTTLS</c>
    /// when asked for, and the login when there is something to log in with; no mailbox is
    /// selected and no <c>LOGOUT</c> is sent. Failures are those <see cref="RunAsync" /> returns
    /// for the same phase.
    /// </summary>
    /// <returns>A success with no bytes transferred, or the failure that stopped the session.</returns>
    public ValueTask<TransferResult> ConnectOnlyAsync() => RunCatchingAsync(OpenOnlyAsync);

    /// <summary>
    /// Hands over the connection the session now talks on, the <c>STARTTLS</c>-secured one when
    /// there is one, which the session then no longer disposes.
    /// </summary>
    /// <returns>The connection, which the caller now owns.</returns>
    public IConnection TakeConnection()
    {
        IConnection connection = securedConnection ?? originalConnection;
        securedConnection = null;
        return connection;
    }

    /// <summary>
    /// Parses the login options, exit 3 when curl rejects them, then runs <paramref name="run" />
    /// and turns the exceptions a broken conversation leaves with into their failures.
    /// </summary>
    private async ValueTask<TransferResult> RunCatchingAsync(Func<ImapLoginOptions, ValueTask<TransferResult>> run)
    {
        TransferResult result = await RunTurningExceptionsIntoFailuresAsync(run).ConfigureAwait(false);

        // A failed APPEND still reports the bytes it sent as %{size_upload} and %{size_request} (STD-581).
        return result.Report is null && sentUploadReport is { } report ? result with { Report = report } : result;
    }

    private async ValueTask<TransferResult> RunTurningExceptionsIntoFailuresAsync(Func<ImapLoginOptions, ValueTask<TransferResult>> run)
    {
        if (ImapLoginOptions.Parse(context.Mail?.LoginOptions ?? context.Url.DecodedOptions, SaslMechanismPreference.SchemesOf(context)) is not { } loginOptions)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, ImapSessionMessages.MalformedUrl);
        }

        try
        {
            return await run(loginOptions).ConfigureAwait(false);
        }
        catch (Exception failure) when (connectPhaseDone && IsFollowedByLogout(failure))
        {
            // Once the connect phase is over curl 8.24.0 still says goodbye (STD-415, STD-587).
            await LogoutAsync().ConfigureAwait(false);
            return TransferFailureOf(failure);
        }
        catch (ImapResponseMissingException missing)
        {
            return TransferResult.Failure(CurlExitCode.RecvError, missing.Message);
        }
        catch (ImapSendFailedException sendFailed)
        {
            // No LOGOUT: the connection is gone, as curl's send error leaves it (STD-440).
            return TransferResult.Failure(CurlExitCode.SendError, sendFailed.Message);
        }
        catch (Exception failure) when (failure is ServerResponseTimeoutException or InvalidDataException or ImapWeirdResponseException)
        {
            return TransferFailureOf(failure);
        }
        catch (ImapHeaderWriteFailedException failed)
        {
            // Nothing more is sent, not even LOGOUT, as curl 8.21.0 does (BL-1138).
            return TransferResult.Failure(CurlExitCode.WriteError, failed.Message);
        }
        catch (SaslAuthenticationFailedException failure)
        {
            // Nothing more is sent, not even LOGOUT, as curl's Schannel build does (BL-781).
            if (failure.InfoLine is { } infoLine)
            {
                context.Events.ReportInfo(infoLine);
            }

            return TransferResult.Failure(failure.ExitCode, failure.Message);
        }
    }

    private static bool IsFollowedByLogout(Exception failure) =>
        failure is ServerResponseTimeoutException or InvalidDataException or ImapWeirdResponseException { HoldsNulByte: true }
            or ImapResponseMissingException;

    /// <summary>The result of a server response timeout, a response line that is too long, a response curl refuses, or a server that closed.</summary>
    private static TransferResult TransferFailureOf(Exception failure) => failure switch
    {
        ServerResponseTimeoutException => TransferResult.Failure(CurlExitCode.OperationTimedOut, failure.Message),
        ImapResponseMissingException => TransferResult.Failure(CurlExitCode.RecvError, failure.Message),
        InvalidDataException => TransferResult.Failure(CurlExitCode.TooLarge, ImapSessionMessages.ResponseLineTooLarge),
        _ => TransferResult.Failure(CurlExitCode.WeirdServerReply, failure.Message),
    };

    /// <summary>The report of the bytes an <c>APPEND</c> sent, or <see langword="null" /> when it sent none.</summary>
    private TransferReport? sentUploadReport;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (securedConnection is not null)
        {
            await securedConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Whether the connect phase is over, or the session carries on one a previous URL left, so a NUL byte later still ends with <c>LOGOUT</c>.</summary>
    private bool connectPhaseDone;

    /// <summary>The engine's key for the report a cancelled transfer leaves on its exception.</summary>
    private const string CancelledReportDataKey = "Curl.Engine.TransferReport";

    /// <summary>Keeps no untagged response: the greeting, <c>STARTTLS</c> and <c>LOGOUT</c> want none.</summary>
    private static readonly Func<string, bool> NoUntagged = static _ => false;

    /// <summary>Keeps every untagged response, as curl does while <c>SELECT</c> waits.</summary>
    private static readonly Func<string, bool> AnyUntagged = static _ => true;

    private static readonly Func<string, bool> IsCapabilityResponse = static line => IsUntaggedResponse(line, CapabilityCommand);

    private static readonly Func<string, bool> IsFetchResponse = static line => IsUntaggedResponse(line, "FETCH");

    /// <summary>
    /// Whether <paramref name="line" /> is an untagged <paramref name="name" /> response as
    /// curl's <c>imap_matchresp</c> judges one: <c>* </c>, an optional number and a space,
    /// then the name in any case followed by a space or by exactly one character before the LF.
    /// </summary>
    /// <param name="line">The line, without its LF.</param>
    /// <param name="name">The response name, such as <c>FETCH</c>.</param>
    /// <returns>Whether the line is that response.</returns>
    internal static bool IsUntaggedResponse(string line, string name)
    {
        int start = ResponseNameStartOf(line);
        int after = start + name.Length;
        return start > 0
            && after < line.Length
            && line.AsSpan(start, name.Length).Equals(name, StringComparison.OrdinalIgnoreCase)
            && (line[after] == ' ' || after + 1 == line.Length);
    }

    /// <summary>
    /// The mailbox's UIDVALIDITY as the last untagged <c>OK [UIDVALIDITY n]</c> (in any case)
    /// of a <c>SELECT</c> response that carries a number reports it, or
    /// <see langword="null" /> when none does.
    /// </summary>
    private static uint? UidValidityOf(IReadOnlyList<string> selectUntagged)
    {
        const string Prefix = "* OK [UIDVALIDITY ";
        uint? validity = null;
        foreach (string line in selectUntagged)
        {
            if (line.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                validity = LeadingNumberOf(line.AsSpan(Prefix.Length)) ?? validity;
            }
        }

        return validity;
    }

    /// <summary>
    /// Whether <paramref name="path" /> names a numeric <c>UIDVALIDITY</c> other than the one
    /// the <paramref name="selected" /> response reported; never when either is missing.
    /// </summary>
    private static bool IsUidValidityChanged(ImapResponse selected, ImapUrlPath path) =>
        UidValidityOf(selected.Untagged) is { } actual
        && path.UidValidity is { } requested
        && LeadingNumberOf(requested) is { } expected
        && actual != expected;

    /// <summary>
    /// The number the digits starting <paramref name="text" /> spell, as curl's
    /// <c>curlx_str_number</c> reads one: <see langword="null" /> when there are none or it
    /// is more than <see cref="uint.MaxValue" />; whatever follows them is ignored.
    /// </summary>
    private static uint? LeadingNumberOf(ReadOnlySpan<char> text)
    {
        int digits = text.IndexOfAnyExceptInRange('0', '9');
        return uint.TryParse(digits < 0 ? text : text[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out uint number)
            ? number
            : null;
    }

    /// <summary>
    /// The size of the literal an untagged <c>FETCH</c> response announces, read as curl
    /// does: digits right after the line's first <c>{</c>, then <c>}</c>; <see langword="null" />
    /// when the line has no such literal.
    /// </summary>
    private static long? LiteralSizeOf(string fetchLine)
    {
        int open = fetchLine.IndexOf('{', StringComparison.Ordinal);
        if (open < 0)
        {
            return null;
        }

        ReadOnlySpan<char> afterBrace = fetchLine.AsSpan(open + 1);
        int digits = afterBrace.IndexOfAnyExceptInRange('0', '9');
        return digits >= 0
            && afterBrace[digits] == '}'
            && long.TryParse(afterBrace[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out long size)
                ? size
                : null;
    }

    /// <summary>
    /// The <c>FETCH</c> curl sends for <paramref name="path" />: <c>UID FETCH</c> for a
    /// <c>UID</c>, else <c>FETCH</c> for a <c>MAILINDEX</c>, then <c>BODY[section]</c> and
    /// <c>&lt;partial&gt;</c> when the URL gives one.
    /// </summary>
    private static string FetchCommandOf(ImapUrlPath path)
    {
        string command = path.Uid is { } uid ? "UID FETCH " + uid : "FETCH " + path.MailIndex;
        command += " BODY[" + path.Section + "]";
        return path.Partial is { } partial ? command + "<" + partial + ">" : command;
    }

    /// <summary>
    /// Where the response name starts in the untagged <paramref name="line" />: after the
    /// <c>* </c>, and after a number and its space when one follows it; -1 when a number is
    /// not followed by a space.
    /// </summary>
    private static int ResponseNameStartOf(string line)
    {
        const int afterStar = 2;
        int digitsEnd = afterStar;
        while (digitsEnd < line.Length && char.IsAsciiDigit(line[digitsEnd]))
        {
            digitsEnd++;
        }

        if (digitsEnd == afterStar)
        {
            return afterStar;
        }

        return digitsEnd < line.Length && line[digitsEnd] == ' ' ? digitsEnd + 1 : -1;
    }

    /// <summary>Opens or resumes the session, then does what the URL asks.</summary>
    private async ValueTask<TransferResult> OpenAndPerformAsync(ImapLoginOptions loginOptions)
    {
        if (await OpenOrResumeAsync(loginOptions).ConfigureAwait(false) is { } failure)
        {
            return failure;
        }

        Phase = ImapSessionPhase.Performing;
        return await PerformAsync().ConfigureAwait(false);
    }

    /// <summary>Opens the session and logs in, and does nothing more.</summary>
    private async ValueTask<TransferResult> OpenOnlyAsync(ImapLoginOptions loginOptions) =>
        await OpenAndLogInAsync(loginOptions).ConfigureAwait(false)
        ?? TransferResult.Success(0);

    /// <summary>
    /// Opens and logs in on a new connection; on one a previous URL left intact, carries on
    /// logged in, sending no <c>LOGOUT</c> at exit unless this transfer leaves it intact too.
    /// </summary>
    private async ValueTask<TransferResult?> OpenOrResumeAsync(ImapLoginOptions loginOptions)
    {
        if (resumesKept)
        {
            connectPhaseDone = true;
            kept.LogsOutOnShutDown = false;
            return null;
        }

        return await OpenAndLogInAsync(loginOptions).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens and logs in with every send and read on the connect phase's token, so a server
    /// that never greets or never answers ends the transfer at <c>--connect-timeout</c> with
    /// exit 28, as curl 8.22.0 does (BL-3532).
    /// </summary>
    private async ValueTask<TransferResult?> OpenAndLogInAsync(ImapLoginOptions loginOptions)
    {
        channel.CancellationToken = connectPhase.Token;
        try
        {
            TransferResult? failed = await OpenAsync().ConfigureAwait(false) ?? await LoginAsync(loginOptions).ConfigureAwait(false);
            ConnectPhaseEnded = context.TimeProvider.GetTimestamp();
            connectPhaseDone = failed is null;
            return failed;
        }
        catch (OperationCanceledException) when (connectPhase.HasPassed)
        {
            return connectPhase.Failure();
        }
        finally
        {
            channel.CancellationToken = context.CancellationToken;
        }
    }

    private async ValueTask<TransferResult?> OpenAsync()
    {
        ImapResponse greeting = await channel.ReadResponseAsync(NoUntagged).ConfigureAwait(false)
            ?? throw new ImapResponseMissingException(channel.LastReadFailure);
        if (greeting.Status == ImapResponseStatus.NotOk)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, ImapSessionMessages.UnexpectedGreeting);
        }

        ImapDiagnosticLogLines.GreetingReceived(context.DiagnosticLog, greeting.Status);
        preauthenticated = greeting.Status == ImapResponseStatus.Preauth;
        if (preauthenticated)
        {
            context.Events.ReportInfo(ImapInfoLines.Preauthenticated);
        }

        return await CapabilityAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Adds every word of <paramref name="capabilityResponse" />'s untagged lines to the
    /// capabilities, and replaces the offered mechanisms with its <c>AUTH=&lt;mech&gt;</c> words.
    /// </summary>
    private void RecordCapabilities(ImapResponse capabilityResponse)
    {
        offeredMechanisms.Clear();
        foreach (string untagged in capabilityResponse.Untagged)
        {
            string[] words = untagged[2..].Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
            capabilities.UnionWith(words);
            offeredMechanisms.AddRange(
                words.Where(word => word.Length > AuthCapabilityPrefix.Length && word.StartsWith(AuthCapabilityPrefix, StringComparison.OrdinalIgnoreCase))
                    .Select(word => word[AuthCapabilityPrefix.Length..]));
        }
    }

    private async ValueTask<TransferResult?> CapabilityAsync()
    {
        ImapResponse response = await ExchangeAsync(CapabilityCommand, IsCapabilityResponse).ConfigureAwait(false);
        RecordCapabilities(response);
        if (secure || context.SslLevel == TransportSecurityLevel.None)
        {
            return null;
        }

        return IsStartTlsOffered(response)
            ? await StartTlsAsync().ConfigureAwait(false)
            : CarryOnInPlaintextOrFail(ImapSessionMessages.StartTlsNotAvailable);
    }

    /// <summary>
    /// Whether <c>STARTTLS</c> may be sent: <c>CAPABILITY</c> was answered <c>OK</c>,
    /// advertised it, and the greeting was not <c>PREAUTH</c>.
    /// </summary>
    private bool IsStartTlsOffered(ImapResponse capabilityResponse) =>
        capabilityResponse.Status == ImapResponseStatus.Ok
        && capabilities.Contains(StartTlsCommand)
        && !preauthenticated;

    /// <summary>
    /// <see langword="null" />, carrying on in plaintext, under <c>--ssl</c>; exit 64 with
    /// <paramref name="message" /> under <c>--ssl-reqd</c>.
    /// </summary>
    private TransferResult? CarryOnInPlaintextOrFail(string message) =>
        context.SslLevel == TransportSecurityLevel.Try
            ? null
            : TransferResult.Failure(CurlExitCode.UseSslFailed, message);

    /// <summary>
    /// Sends <c>STARTTLS</c> and upgrades on its <c>OK</c>; any other answer carries on in
    /// plaintext under <c>--ssl</c> and is exit 64 under <c>--ssl-reqd</c>.
    /// </summary>
    private async ValueTask<TransferResult?> StartTlsAsync()
    {
        ImapResponse response = await ExchangeAsync(StartTlsCommand, NoUntagged).ConfigureAwait(false);
        if (channel.HasUnreadBytes)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, ImapSessionMessages.WeirdServerReply);
        }

        return response.Status == ImapResponseStatus.Ok
            ? await UpgradeAsync().ConfigureAwait(false)
            : CarryOnInPlaintextOrFail(ImapSessionMessages.StartTlsDenied);
    }

    /// <summary>
    /// Runs the TLS handshake over the connection, reporting it to the transfer's events, and
    /// asks for the capabilities again over the secured one; a failed handshake ends the
    /// session with its exit code and no <c>LOGOUT</c>. A completed one reports the connect's
    /// <c>Established connection</c> line again, as curl 8.21.0 writes it a second time
    /// between <c>OK Begin TLS negotiation now</c> and the second <c>CAPABILITY</c>
    /// (measured, BL-1084).
    /// </summary>
    private async ValueTask<TransferResult?> UpgradeAsync()
    {
        ConnectResult secured = await tlsProvider
            .AuthenticateAsClientAsync(channel.Connection, context.Url.IdnHost, context.Events, channel.CancellationToken)
            .ConfigureAwait(false);
        // A refused certificate's failure lists what the server sent too (STD-529, ADR-1713).
        UpgradePeerCertificates = secured.PeerCertificates;
        if (secured.Connection is not { } connection)
        {
            return TransferResult.Failure(secured.ExitCode, secured.ErrorMessage!) with { IsErrorMessageEchoed = secured.IsErrorMessageEchoed };
        }

        if (opened is not null)
        {
            context.Events.ReportConnectionOpened(opened);
        }

        UpgradeHandshakeEnded = context.TimeProvider.GetTimestamp();
        securedConnection = connection;
        channel.SwitchTo(connection);
        secure = true;
        ImapDiagnosticLogLines.TlsUpgraded(context.DiagnosticLog);
        return await CapabilityAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Logs in as <see cref="ImapAuthentication" /> describes, unless the greeting was
    /// <c>PREAUTH</c>.
    /// </summary>
    private async ValueTask<TransferResult?> LoginAsync(ImapLoginOptions loginOptions) =>
        preauthenticated
            ? null
            : await new ImapAuthentication(channel, saslAuthenticator, context)
                .AuthenticateAsync(loginOptions, offeredMechanisms, capabilities).ConfigureAwait(false);

    /// <summary>
    /// Once the session is open, does what curl does for the URL and <c>-X</c>: a path or
    /// command that is malformed or decodes to a control byte is exit 3 after <c>LOGOUT</c>;
    /// an upload is appended to the URL's mailbox (BL-557); a mailbox with a
    /// command, a <c>UID</c>, a <c>MAILINDEX</c> or a search query is selected first;
    /// anything else sends the command, or <c>LIST</c>, straight away.
    /// </summary>
    private async ValueTask<TransferResult> PerformAsync()
    {
        if (ImapUrlPath.Parse(context.Url.AbsolutePath) is not { } path
            || !TryDecodeCustomCommand(out string? customCommand))
        {
            return await LogoutAndFailAsync(CurlExitCode.UrlMalformat, ImapSessionMessages.MalformedUrl).ConfigureAwait(false);
        }

        return context.Upload is { } upload
            ? await AppendAsync(path, upload).ConfigureAwait(false)
            : await PerformForAsync(path, customCommand).ConfigureAwait(false);
    }

    /// <summary>
    /// Uploads <paramref name="upload" /> to the mailbox of <paramref name="path" /> as
    /// <see cref="ImapAppend" /> describes, then sends <c>LOGOUT</c> whatever became of it.
    /// </summary>
    private async ValueTask<TransferResult> AppendAsync(ImapUrlPath path, Stream upload)
    {
        var append = new ImapAppend(channel, context) { ConvertsAsciiUploads = ConvertsAsciiUploads };
        TransferResult result;
        try
        {
            result = await append.AppendAsync(path.Mailbox, upload).ConfigureAwait(false);
        }
        catch (OperationCanceledException cancelled) when (append.ReportOfBytesSent() is { } report)
        {
            // -m or --speed-limit ending the upload: the engine takes the report off the exception (STD-581).
            cancelled.Data[CancelledReportDataKey] = report;
            throw;
        }
        finally
        {
            sentUploadReport = append.ReportOfBytesSent();
            if (append.IsMessageSent)
            {
                Phase = ImapSessionPhase.Completing;
            }
        }

        await LogoutOrKeepAsync(result.ExitCode == CurlExitCode.Ok).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Selects the mailbox of <paramref name="path" /> first when it comes with a command, a
    /// <c>UID</c>, a <c>MAILINDEX</c> or a search query; otherwise sends
    /// <paramref name="customCommand" />, or <c>LIST</c> when there is none.
    /// </summary>
    private ValueTask<TransferResult> PerformForAsync(ImapUrlPath path, string? customCommand)
    {
        string? query = SearchQueryOf(path);
        if (path.Mailbox is { } mailbox && AsksForASelectedMailbox(path, customCommand, query))
        {
            return IsSelected(mailbox, path)
                ? AfterSelectAsync(path, customCommand, query)
                : SelectAsync(mailbox, path, customCommand, query);
        }

        return customCommand is null
            ? ListAsync("LIST \"" + EscapedMailboxOf(path) + "\" *", ImapListedResponses.ListWanted)
            : SendCustomCommandAsync(customCommand);
    }

    /// <summary>
    /// Whether what is asked for works on a selected mailbox: a <c>-X</c> command, a
    /// <c>UID</c>, a <c>MAILINDEX</c> or a search query.
    /// </summary>
    private static bool AsksForASelectedMailbox(ImapUrlPath path, string? customCommand, string? query) =>
        (customCommand ?? path.Uid ?? path.MailIndex ?? query) is not null;

    /// <summary>Sends <paramref name="customCommand" /> and writes the responses curl writes for it.</summary>
    private ValueTask<TransferResult> SendCustomCommandAsync(string customCommand) =>
        ListAsync(customCommand, ImapListedResponses.CustomWanted(customCommand), ignoresContinuation: true);

    /// <summary>
    /// What follows a successful <c>SELECT</c>: <paramref name="customCommand" /> when there
    /// is one, else <c>SEARCH</c> with <paramref name="query" /> when there is one, else the
    /// <c>FETCH</c>.
    /// </summary>
    private ValueTask<TransferResult> AfterSelectAsync(ImapUrlPath path, string? customCommand, string? query) =>
        customCommand is not null ? SendCustomCommandAsync(customCommand)
        : query is not null ? ListAsync("SEARCH " + query, ImapListedResponses.SearchWanted)
        : FetchAsync(path);

    /// <summary>
    /// The mailbox of <paramref name="path" /> as curl puts it between <c>LIST</c>'s quotes:
    /// each <c>\</c> and <c>"</c> escaped by a <c>\</c>, and empty when there is none.
    /// </summary>
    private static string EscapedMailboxOf(ImapUrlPath path) =>
        (path.Mailbox ?? string.Empty).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    /// <summary>
    /// Percent-decodes the <c>-X</c> command as curl does; <see langword="false" /> when it
    /// decodes to a control byte. No command decodes to <see langword="null" />.
    /// </summary>
    private bool TryDecodeCustomCommand(out string? customCommand)
    {
        string? typed = context.Mail?.CustomCommand;
        customCommand = typed is null ? null : ImapUrlPath.Decode(ImapCommandLineText.Platform.ToWire(typed));
        return typed is null || customCommand is not null;
    }

    /// <summary>
    /// The URL's query, percent-decoded, as curl searches with it: only for a mailbox with no
    /// <c>UID</c> or <c>MAILINDEX</c>, and none when it is empty or decodes to a control byte.
    /// </summary>
    private string? SearchQueryOf(ImapUrlPath path) =>
        path.Mailbox is not null && (path.Uid ?? path.MailIndex) is null && context.Url.Query is { Length: > 0 } query
            ? ImapUrlPath.Decode(query)
            : null;

    /// <summary>
    /// Sends <c>SELECT</c> for <paramref name="mailbox" />: other than <c>OK</c> is exit 67,
    /// a UIDVALIDITY other than the URL's is exit 78, each after <c>LOGOUT</c>; otherwise
    /// <paramref name="customCommand" /> is sent when there is one, else <c>SEARCH</c> with
    /// <paramref name="query" /> when there is one, else the message is fetched.
    /// </summary>
    private async ValueTask<TransferResult> SelectAsync(string mailbox, ImapUrlPath path, string? customCommand, string? query)
    {
        selectedMailbox = null;
        selectedUidValidity = null;
        await channel.SendCommandAsync("SELECT " + ImapQuoting.AtomOrQuoted(mailbox)).ConfigureAwait(false);
        ReportTransferPhaseCounters();
        ImapResponse selected = await ReadTaggedResponseAsync(AnyUntagged).ConfigureAwait(false);
        if (selected.Status != ImapResponseStatus.Ok)
        {
            return await LogoutAndFailAsync(CurlExitCode.LoginDenied, ImapSessionMessages.SelectFailed).ConfigureAwait(false);
        }

        if (IsUidValidityChanged(selected, path))
        {
            return await LogoutAndFailAsync(CurlExitCode.RemoteFileNotFound, ImapSessionMessages.UidValidityChanged).ConfigureAwait(false);
        }

        selectedMailbox = mailbox;
        selectedUidValidity = UidValidityOf(selected.Untagged);
        return await AfterSelectAsync(path, customCommand, query).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether <paramref name="mailbox" /> is already selected on the connection, as curl's
    /// <c>imap_perform</c> judges it: the same name in the same case (curl 8.23.0), and the URL's
    /// UIDVALIDITY, when it gives a number and the selection reported one, the same (upstream test 804).
    /// </summary>
    private bool IsSelected(string mailbox, ImapUrlPath path) =>
        string.Equals(mailbox, selectedMailbox, StringComparison.Ordinal)
        && (selectedUidValidity is not { } actual
            || path.UidValidity is not { } requested
            || LeadingNumberOf(requested) is not { } expected
            || actual == expected);

    /// <summary>
    /// Sends <paramref name="command" /> (a <c>LIST</c>, a <c>SEARCH</c> or the <c>-X</c>
    /// command) and writes each untagged response <paramref name="isWanted" /> accepts to the
    /// output, line end included, until the command completes: <c>OK</c> is a success and
    /// anything else exit 21, each after <c>LOGOUT</c>. A written response announcing a literal
    /// ends the listing: the literal's bytes follow it to the output, then <c>LOGOUT</c> with
    /// the rest of the response unread, as curl does. A continuation line is skipped when <paramref name="ignoresContinuation" /> (the <c>-X</c> command), exit 8 otherwise.
    /// </summary>
    private async ValueTask<TransferResult> ListAsync(string command, Func<string, bool> isWanted, bool ignoresContinuation = false)
    {
        await channel.SendCommandAsync(command).ConfigureAwait(false);
        ReportTransferPhaseCounters();
        long written = 0;
        while (true)
        {
            ImapResponse read = await channel.ReadUntaggedAsync(isWanted, ignoresContinuation).ConfigureAwait(false);
            if (read.Status != ImapResponseStatus.Untagged)
            {
                return read.Status == ImapResponseStatus.Ok
                    ? await LogoutAndSucceedAsync(written).ConfigureAwait(false)
                    : await LogoutAndFailAsync(CurlExitCode.QuoteError, ImapSessionMessages.QuoteCommandFailed, written).ConfigureAwait(false);
            }

            long? literalSize = ReportedLiteralSizeOf(read.Untagged[0]);
            byte[] line = Encoding.Latin1.GetBytes(read.Untagged[0] + "\n");
            context.Events.ReportDataReceived(line);
            if (await WriteBodyAsync(line, written).ConfigureAwait(false) is { } failure)
            {
                return await LogoutIfBodyRefusedAsync(failure).ConfigureAwait(false);
            }

            long writtenBeforeLine = written;
            written += line.Length;
            if (literalSize is { } size)
            {
                return await CopyListedLiteralAsync(size, written, writtenBeforeLine, ignoresContinuation).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// The size of the literal the listed <paramref name="response" /> announces, reported as
    /// curl's <c>Found N bytes to download</c>; <see langword="null" /> when it announces none.
    /// </summary>
    private long? ReportedLiteralSizeOf(string response)
    {
        long? size = ImapListedResponses.LiteralSizeOf(response);
        if (size is { } announced)
        {
            context.Events.ReportInfo(ImapInfoLines.Found(announced));
        }

        return size;
    }

    /// <summary>
    /// Copies the literal a listed response announced, <paramref name="written" /> bytes
    /// already written, then sends <c>LOGOUT</c> with the rest of the response unread. When
    /// <paramref name="writtenByEarlierLines" /> is above zero, curl counts those bytes of earlier
    /// listed lines against the literal's size and ends the transfer with exit 18 and no
    /// <c>LOGOUT</c> (measured with curl 8.23.0, 2026-12-07; STD-357).
    /// </summary>
    private async ValueTask<TransferResult> CopyListedLiteralAsync(long size, long written, long writtenByEarlierLines, bool isCustomCommand)
    {
        Phase = ImapSessionPhase.Transferring;

        // curl sets up no download, so no final FETCH state, when the literal came whole with its line.
        bool literalCameWhole = channel.UnreadByteCount >= size;
        if (await CopyLiteralAsync(size, written, reportsProgress: false).ConfigureAwait(false) is { } failure)
        {
            return await LogoutIfBodyRefusedAsync(failure).ConfigureAwait(false);
        }

        // curl 8.24.0 fails a response whose already-read remainder holds another literal (BL-6803).
        if (channel.UnreadBytesHoldLiteral())
        {
            return await LogoutAndFailAsync(CurlExitCode.WeirdServerReply, ImapSessionMessages.MultipleLiterals, written + size).ConfigureAwait(false);
        }

        if (writtenByEarlierLines > 0)
        {
            return TransferResult.Failure(CurlExitCode.PartialFile, ImapSessionMessages.TransferClosedPastTheLiteral(writtenByEarlierLines), written + size);
        }

        return await FinishListedLiteralAsync(isCustomCommand && !literalCameWhole, written + size).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends a listing whose literal is copied: a custom command whose literal did not come whole with its
    /// line first waits for its completion, as curl's final <c>FETCH</c> state does (BL-6803); then <c>LOGOUT</c>.
    /// </summary>
    private async ValueTask<TransferResult> FinishListedLiteralAsync(bool waitsForCompletion, long bytesWritten)
    {
        if (!waitsForCompletion)
        {
            return await LogoutAndSucceedAsync(bytesWritten).ConfigureAwait(false);
        }

        ImapResponse completion = await channel.ReadFetchCompletionAsync(ignoresContinuation: true).ConfigureAwait(false)
            ?? throw new ImapResponseMissingException(channel.LastReadFailure);
        return completion.Status == ImapResponseStatus.Ok
            ? await LogoutAndSucceedAsync(bytesWritten).ConfigureAwait(false)
            : await LogoutAndFailAsync(CurlExitCode.WeirdServerReply, FetchCompletionFailureText(completion.Status), bytesWritten).ConfigureAwait(false);
    }

    /// <summary>The text curl prints when the final <c>FETCH</c> state ends with <paramref name="status" /> in place of <c>OK</c>.</summary>
    private static string FetchCompletionFailureText(ImapResponseStatus status) =>
        status == ImapResponseStatus.MultipleLiterals ? ImapSessionMessages.MultipleLiterals : ImapSessionMessages.WeirdServerReply;

    /// <summary>
    /// Sends <c>LOGOUT</c> before returning <paramref name="failure" /> when it is a listing's
    /// body refused under <c>-I</c> or cut at <c>--max-filesize</c>, as curl 8.21.0 does
    /// (measured 2026-10-03); any other failure is returned as it is.
    /// </summary>
    private async ValueTask<TransferResult> LogoutIfBodyRefusedAsync(TransferResult failure)
    {
        if (failure.ExitCode is CurlExitCode.WeirdServerReply or CurlExitCode.FilesizeExceeded)
        {
            await LogoutAsync().ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Sends the <c>FETCH</c> and waits for its untagged <c>FETCH</c> response: a completion
    /// first is exit 78 and a response with no literal exit 8, each after <c>LOGOUT</c>;
    /// otherwise the literal is written to the output.
    /// </summary>
    private async ValueTask<TransferResult> FetchAsync(ImapUrlPath path)
    {
        await channel.SendCommandAsync(FetchCommandOf(path)).ConfigureAwait(false);
        ReportTransferPhaseCounters();
        ImapResponse read = await channel.ReadUntaggedAsync(IsFetchResponse).ConfigureAwait(false);
        if (read.Status != ImapResponseStatus.Untagged)
        {
            return await LogoutAndFailAsync(CurlExitCode.RemoteFileNotFound, ImapSessionMessages.RemoteFileNotFound).ConfigureAwait(false);
        }

        if (LiteralSizeOf(read.Untagged[0]) is not { } size)
        {
            return await LogoutAndFailAsync(CurlExitCode.WeirdServerReply, ImapSessionMessages.FetchResponseUnparsed).ConfigureAwait(false);
        }

        context.Events.ReportInfo(ImapInfoLines.Found(size));
        return await DownloadAsync(size).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the literal's <paramref name="size" /> bytes to the output, then reads the rest
    /// of the <c>FETCH</c> response: its completion other than <c>OK</c> is exit 8 after
    /// <c>LOGOUT</c>. The server closing inside the literal is exit 18 and the output failing
    /// exit 23, both without <c>LOGOUT</c>, as curl drops a connection a transfer failed on.
    /// </summary>
    private async ValueTask<TransferResult> DownloadAsync(long size)
    {
        Phase = ImapSessionPhase.Transferring;
        context.Progress.ReportDataPhaseBegan();
        if (await CopyLiteralAsync(size, 0, reportsProgress: true).ConfigureAwait(false) is { } failure)
        {
            // -I refusing the literal sends LOGOUT unless the server has already hung up (CGR-233, BL-4935); --max-filesize cutting it
            // sends LOGOUT even when the whole response arrived in one segment (curl 8.23.0 measured 2026-12-07, STD-358, BL-6513).
            return failure.ExitCode == CurlExitCode.FilesizeExceeded || (failure.ExitCode == CurlExitCode.WeirdServerReply && !channel.Connection.HasPeerClosed)
                ? await LogoutIfBodyRefusedAsync(failure).ConfigureAwait(false)
                : failure;
        }

        Phase = ImapSessionPhase.Completing;
        context.Progress.ReportControlPhaseBegan();
        if (await ReadDownloadCompletionAsync().ConfigureAwait(false) is not { } completion)
        {
            return await LogoutAndFailAsync(CurlExitCode.OperationTimedOut, ReplyToMessageTimeoutException.MessageTextAfterMessage, size).ConfigureAwait(false);
        }

        if (completion.Status != ImapResponseStatus.Ok)
        {
            return await LogoutAndFailAsync(CurlExitCode.WeirdServerReply, FetchCompletionFailureText(completion.Status), size).ConfigureAwait(false);
        }

        await LogoutOrKeepAsync(keeps: true).ConfigureAwait(false);
        return TransferResult.Success(size);
    }

    /// <summary>
    /// The completion of a <c>FETCH</c> whose literal is written, or <see langword="null" /> when the server response
    /// timeout or <c>-m</c> passed waiting for it, which curl 8.24.0 reports as <c>Timeout was reached</c> (STD-580).
    /// </summary>
    private async ValueTask<ImapResponse?> ReadDownloadCompletionAsync()
    {
        try
        {
            return await channel.ReadFetchCompletionAsync(ignoresContinuation: false).ConfigureAwait(false)
                ?? throw new ImapResponseMissingException(channel.LastReadFailure);
        }
        catch (ServerResponseTimeoutException)
        {
            return null;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// Copies the literal's <paramref name="size" /> bytes from the connection to the output,
    /// <paramref name="writtenBefore" /> bytes already written. The server closing inside the
    /// literal is exit 18, a read failing inside it (a TCP reset) exit 56 and the output failing exit 23.
    /// </summary>
    /// <param name="size">The literal's size.</param>
    /// <param name="writtenBefore">The bytes written before the literal.</param>
    /// <param name="reportsProgress">
    /// Whether each piece written is reported, as curl reports a <c>FETCH</c> literal and not
    /// a listed one (BL-559): to the progress meter and, for the piece that arrived with the
    /// response line, as <see cref="ImapInfoLines.Written" />. Every piece, listed or not, is
    /// reported as data received before it is written, the empty piece of a server hanging up
    /// included.
    /// </param>
    /// <returns><see langword="null" /> once every byte is written, else the failure.</returns>
    private async ValueTask<TransferResult?> CopyLiteralAsync(long size, long writtenBefore, bool reportsProgress)
    {
        long copied = 0;
        while (copied < size)
        {
            bool arrivedWithResponse = channel.HasUnreadBytes;
            ReadOnlyMemory<byte> piece = await channel.ReadLiteralPieceAsync(size - copied).ConfigureAwait(false);
            context.Events.ReportDataReceived(piece.Span);
            if (piece.IsEmpty)
            {
                if (channel.LastReadFailure is { } readFailure)
                {
                    return TransferResult.Failure(CurlExitCode.RecvError, ImapSessionMessages.ReceiveFailed(readFailure), writtenBefore + copied);
                }

                return TransferResult.Failure(CurlExitCode.PartialFile, ImapSessionMessages.LiteralCutShort(size - copied), writtenBefore + copied);
            }

            if (await WriteBodyAsync(piece, writtenBefore + copied).ConfigureAwait(false) is { } failure)
            {
                return failure;
            }

            copied += piece.Length;
            if (reportsProgress)
            {
                ReportFetched(copied, size, arrivedWithResponse);
            }
        }

        return null;
    }

    /// <summary>
    /// Reports the progress counters reset, once per transfer, after the first command of the transfer phase, as
    /// curl 8.24.0's meter shows it (measured, BL-7508).
    /// </summary>
    private void ReportTransferPhaseCounters()
    {
        if (!countersReset)
        {
            countersReset = true;
            context.Progress.ReportCountersReset();
        }
    }

    private bool countersReset;

    /// <summary>
    /// Reports <paramref name="copied" /> of the <c>FETCH</c> literal's <paramref name="size" />
    /// bytes written: to the progress meter, or, when the piece just written arrived with the
    /// response line, as curl's <c>Written N bytes, M bytes are left for transfer</c> alone,
    /// as curl 8.24.0's meter does not count those bytes (measured, BL-7508).
    /// </summary>
    private void ReportFetched(long copied, long size, bool arrivedWithResponse)
    {
        if (arrivedWithResponse)
        {
            context.Events.ReportInfo(ImapInfoLines.Written(copied, size - copied));
        }
        else
        {
            context.Progress.ReportDownloaded(copied, size);
        }
    }

    private async ValueTask<TransferResult> LogoutAndSucceedAsync(long bytesTransferred)
    {
        await LogoutOrKeepAsync(keeps: true).ConfigureAwait(false);
        return TransferResult.Success(bytesTransferred);
    }

    /// <summary>
    /// Writes the body bytes <paramref name="piece" /> to the output, <paramref name="written" />
    /// bytes already written, as curl 8.21.0's <c>cw_download_write</c> lets them through: under
    /// <c>-I</c> nothing is written and the transfer is exit 8; past <c>--max-filesize</c> the
    /// bytes left under it are written and the transfer is exit 63, a body exactly at the
    /// limit passing. Either failure is reported as one while logged in (BL-1311).
    /// </summary>
    private async ValueTask<TransferResult?> WriteBodyAsync(ReadOnlyMemory<byte> piece, long written)
    {
        if (context.NoBody)
        {
            Phase = ImapSessionPhase.Performing;
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, ImapSessionMessages.WeirdServerReply, written);
        }

        int allowed = maxFileSize is { } max ? (int)Math.Min(piece.Length, max - written) : piece.Length;
        if (await WriteOutputAsync(piece[..allowed], written).ConfigureAwait(false) is { } failure)
        {
            return failure;
        }

        if (allowed == piece.Length)
        {
            return null;
        }

        Phase = ImapSessionPhase.Performing;
        return TransferResult.Failure(
            CurlExitCode.FilesizeExceeded, ImapSessionMessages.MaxFileSizeExceeded(maxFileSize!.Value, written + allowed), written + allowed);
    }

    /// <summary>Writes <paramref name="piece" /> to the output; exit 23 when the output fails.</summary>
    private async ValueTask<TransferResult?> WriteOutputAsync(ReadOnlyMemory<byte> piece, long written)
    {
        try
        {
            await context.Output.WriteAsync(piece, context.CancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (IOException exception)
        {
            int accepted = exception is OutputWriteFailedException failed ? failed.BytesAccepted : 0;
            return TransferResult.Failure(
                CurlExitCode.WriteError, ImapSessionMessages.OutputWriteFailed(piece.Length, accepted), written);
        }
    }

    private async ValueTask<TransferResult> LogoutAndFailAsync(CurlExitCode exitCode, string message, long bytesTransferred = 0)
    {
        await LogoutAsync().ConfigureAwait(false);
        return TransferResult.Failure(exitCode, message, bytesTransferred);
    }

    /// <summary>
    /// Hands the connection back to the run's connection cache for the next URL when
    /// <paramref name="keeps" /> is set, with the commands sent and the mailbox selected, instead
    /// of sending <c>LOGOUT</c>, as curl 8.21.0 keeps a connection its <c>imap_done</c> leaves
    /// valid (BL-1987); otherwise, or when the connection cannot be kept, sends <c>LOGOUT</c>.
    /// Only a pooled connection the session still talks on, not one <c>STARTTLS</c> replaced,
    /// can be kept.
    /// </summary>
    private async ValueTask LogoutOrKeepAsync(bool keeps)
    {
        if (keeps && securedConnection is null && originalConnection.TryHoldSession(kept))
        {
            kept.Remember(channel.CommandsSent, selectedMailbox, selectedUidValidity);
            originalConnection.MarkReusable();
            return;
        }

        await LogoutAsync().ConfigureAwait(false);
    }

    private async ValueTask LogoutAsync()
    {
        channel.StopReporting();
        await channel.RunShutdownBoundedAsync(ExchangeLogoutAsync).ConfigureAwait(false);
    }

    private async ValueTask ExchangeLogoutAsync()
    {
        await channel.SendCommandAsync("LOGOUT").ConfigureAwait(false);
        try
        {
            await channel.ReadResponseAsync(NoUntagged).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
        }
        catch (ImapWeirdResponseException)
        {
        }
    }

    private async ValueTask<ImapResponse> ExchangeAsync(string command, Func<string, bool> isWanted)
    {
        await channel.SendCommandAsync(command).ConfigureAwait(false);
        return await ReadTaggedResponseAsync(isWanted).ConfigureAwait(false);
    }

    private async ValueTask<ImapResponse> ReadTaggedResponseAsync(Func<string, bool> isWanted) =>
        await channel.ReadResponseAsync(isWanted).ConfigureAwait(false) ?? throw new ImapResponseMissingException(channel.LastReadFailure);
}

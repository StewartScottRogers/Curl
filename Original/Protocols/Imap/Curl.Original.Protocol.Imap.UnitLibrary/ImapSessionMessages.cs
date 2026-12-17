using System.Collections.Frozen;
using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// The messages curl 8.21.0 prints when an IMAP session fails to open or to fetch, each measured with
/// <c>Record-CurlExchange.ps1 -Imap</c> (BL-553, BL-555, BL-557).
/// </summary>
internal static class ImapSessionMessages
{
    /// <summary>The user name or password held a byte below 0x20 (exit 43), curl 8.22.0's text (BL-2177).</summary>
    internal const string CredentialsHaveControlCode = "control code detected in credentials";

    /// <summary>
    /// The server closed the connection before a reply was complete (exit 56), with the errno of this
    /// platform's curl: <see cref="ResponseReadingFailedWithErrno" /> for the running operating system.
    /// </summary>
    internal static readonly string ResponseReadingFailed =
        ResponseReadingFailedWithErrno(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS());

    /// <summary>The message of a message piece that could not be sent with no socket error in it: curl's <c>CURLE_SEND_ERROR</c> text (STD-440).</summary>
    internal const string SendFailed = "Failed sending data to the peer";

    /// <summary>The message of a reply or response cut short: curl's <c>Recv failure: &lt;words&gt;</c> for a read that failed with a socket error, else <see cref="ResponseReadingFailed" /> (STD-414).</summary>
    /// <param name="failure">What the read threw, or <see langword="null" /> for a clean close.</param>
    /// <returns>The message.</returns>
    internal static string ResponseMissing(IOException? failure) =>
        (failure is null ? null : CurlSocketErrorText.ReceiveFailure(failure)) ?? ResponseReadingFailed;

    /// <summary>
    /// The text curl prints when a reply cannot be read: curl formats whatever <c>errno</c> holds, which
    /// is 0 on Windows (Schannel build) and the <c>EINPROGRESS</c> left by the non-blocking connect on
    /// the OpenSSL builds: 115 on Linux, measured with curl 8.23.0 for IMAP (BL-6472, as SMTP in BL-6456), and 36 on
    /// macOS, its value there, not measured.
    /// </summary>
    /// <param name="isWindows">Whether the operating system is Windows.</param>
    /// <param name="isMacOs">Whether the operating system is macOS.</param>
    /// <returns>The message.</returns>
    internal static string ResponseReadingFailedWithErrno(bool isWindows, bool isMacOs)
    {
        int errno = isWindows ? 0 : isMacOs ? 36 : 115;
        return string.Create(CultureInfo.InvariantCulture, $"response reading failed (errno: {errno})");
    }

    /// <summary>A response line reached 65536 bytes (exit 100).</summary>
    internal const string ResponseLineTooLarge = "A value or data field grew larger than allowed";

    /// <summary>The greeting was neither <c>* OK</c> nor <c>* PREAUTH</c> (exit 8).</summary>
    internal const string UnexpectedGreeting = "Got unexpected imap-server response";

    /// <summary>A <c>+</c> continuation arrived while no command wanted one (exit 8).</summary>
    internal const string UnexpectedContinuation = "Unexpected continuation response";

    /// <summary>A <c>FETCH</c> response held a second literal, which only the first can be downloaded of (exit 8, curl 8.24.0).</summary>
    internal const string MultipleLiterals = "Multiple literals in FETCH response, only the first can be downloaded";

    /// <summary>A response line held a NUL byte (exit 8).</summary>
    internal const string NulByteInLine = "NUL byte in server response line";

    /// <summary>More bytes followed the tagged answer to <c>STARTTLS</c> in the same read (exit 8).</summary>
    internal const string WeirdServerReply = "Weird server reply";

    /// <summary>
    /// <c>--ssl-reqd</c>, and <c>CAPABILITY</c> did not advertise <c>STARTTLS</c>, was not
    /// answered <c>OK</c>, or the greeting was <c>PREAUTH</c> (exit 64).
    /// </summary>
    internal const string StartTlsNotAvailable = "STARTTLS not available.";

    /// <summary><c>--ssl-reqd</c> and <c>STARTTLS</c> was answered other than <c>OK</c> (exit 64).</summary>
    internal const string StartTlsDenied = "STARTTLS denied";

    /// <summary>The URL's path is malformed as an IMAP URL (exit 3); curl prints its error text.</summary>
    internal const string MalformedUrl = "URL using bad/illegal format or missing URL";

    /// <summary>
    /// <c>AUTHENTICATE</c> failed, or no login could be attempted with what the transfer has
    /// (exit 67); curl prints its error text.
    /// </summary>
    internal const string LoginDenied = "Login denied";

    /// <summary>
    /// Every mechanism tried was cancelled with <c>*</c> over a challenge that was not base64,
    /// and <c>LOGIN</c> may not be sent (exit 67, BL-1220); <c>-v</c> writes it.
    /// </summary>
    internal const string AuthenticationCancelled = "Authentication cancelled";

    /// <summary><c>SELECT</c> was answered other than <c>OK</c> (exit 67).</summary>
    internal const string SelectFailed = "Select failed";

    /// <summary>
    /// The URL's <c>UIDVALIDITY</c> is not the one <c>SELECT</c> reported (exit 78).
    /// </summary>
    internal const string UidValidityChanged = "Mailbox UIDVALIDITY has changed";

    /// <summary>
    /// <c>FETCH</c> completed with no untagged <c>FETCH</c> response, whatever its status
    /// (exit 78); curl prints its error text.
    /// </summary>
    internal const string RemoteFileNotFound = "Remote file not found";

    /// <summary>
    /// A <c>LIST</c>, a <c>SEARCH</c> or the <c>-X</c> command completed other than <c>OK</c>
    /// (exit 21); curl prints its error text.
    /// </summary>
    internal const string QuoteCommandFailed = "Quote command returned error";

    /// <summary>An upload's URL names no mailbox to <c>APPEND</c> to (exit 3).</summary>
    internal const string AppendWithoutMailbox = "Cannot APPEND without a mailbox.";

    /// <summary>
    /// <c>--crlf</c> was given with an upload, whose converted size cannot be known before
    /// <c>APPEND</c> announces it (exit 25).
    /// </summary>
    internal const string AppendWithCrlfConversion = "Cannot APPEND with CRLF conversion making size unknown";

    /// <summary>An upload's size is not known before it is sent, as with <c>-T -</c> (exit 25).</summary>
    internal const string AppendWithUnknownSize = "Cannot APPEND with unknown input file size";

    /// <summary>
    /// <c>APPEND</c> was answered other than with a <c>+</c> continuation, or completed other
    /// than <c>OK</c> (exit 25); curl prints its error text.
    /// </summary>
    internal const string UploadFailed = "Upload failed (at start/before it took off)";

    /// <summary>The untagged <c>FETCH</c> response announced no literal <c>{n}</c> (exit 8).</summary>
    internal const string FetchResponseUnparsed = "Failed to parse FETCH response.";

    /// <summary>
    /// <c>LOGIN</c> was answered other than <c>OK</c> (exit 67). curl formats its response
    /// code with <c>%c</c>, so the message ends in a control character: 2 for <c>NO</c>,
    /// <c>BAD</c> and the like, 3 for <c>PREAUTH</c>.
    /// </summary>
    /// <param name="status">How the <c>LOGIN</c> completed.</param>
    /// <returns>The message, such as <c>Access denied. \u0002</c>.</returns>
    internal static string AccessDenied(ImapResponseStatus status) =>
        "Access denied. " + (status == ImapResponseStatus.Preauth ? '\u0003' : '\u0002');

    /// <summary>A read inside a literal failed (exit 56, STD-413): curl's <c>Recv failure: ...</c> line, else its own text for the exit code.</summary>
    /// <param name="failure">What the connection threw.</param>
    /// <returns>The message, such as <c>Recv failure: Connection was reset</c>.</returns>
    internal static string ReceiveFailed(IOException failure) =>
        CurlSocketErrorText.ReceiveFailure(failure) ?? ReceiveFailureText;

    /// <summary>Curl's text for exit 56 when the failed read carries no socket error.</summary>
    internal const string ReceiveFailureText = "Failure when receiving data from the peer";

    /// <summary>The server closed the connection <paramref name="missing" /> bytes short of the literal (exit 18).</summary>
    /// <param name="missing">The literal's bytes that never arrived.</param>
    /// <returns>The message, such as <c>end of response with 90 bytes missing</c>.</returns>
    internal static string LiteralCutShort(long missing) =>
        string.Create(CultureInfo.InvariantCulture, $"end of response with {missing} bytes missing");

    /// <summary>
    /// The literal of a listed line that follows written lines was copied whole, yet curl counts
    /// those earlier lines against its size and ends the transfer (exit 18).
    /// </summary>
    /// <param name="earlierLineBytes">The bytes of the earlier listed lines written.</param>
    /// <returns>The message, such as <c>transfer closed with -35 bytes remaining to read</c>.</returns>
    internal static string TransferClosedPastTheLiteral(long earlierLineBytes) =>
        string.Create(CultureInfo.InvariantCulture, $"transfer closed with -{earlierLineBytes} bytes remaining to read");

    /// <summary>The output stopped accepting the message's bytes (exit 23).</summary>
    /// <param name="passed">The bytes offered to the output: one read's worth.</param>
    /// <param name="returned">The bytes of those the output accepted before it failed.</param>
    /// <returns>The message to report.</returns>
    internal static string OutputWriteFailed(int passed, int returned) =>
        string.Create(CultureInfo.InvariantCulture, $"Failure writing output to destination, passed {passed} returned {returned}");

    /// <summary>
    /// The body ran past <c>--max-filesize</c> (exit 63), as curl 8.21.0's
    /// <c>cw_download_write</c> formats it (BL-1311).
    /// </summary>
    /// <param name="maxFileSize">The limit.</param>
    /// <param name="written">The body bytes written before the transfer stopped.</param>
    /// <returns>The message, such as <c>Exceeded the maximum allowed file size (3) with 3 bytes</c>.</returns>
    internal static string MaxFileSizeExceeded(long maxFileSize, long written) =>
        string.Create(CultureInfo.InvariantCulture, $"Exceeded the maximum allowed file size ({maxFileSize}) with {written} bytes");

    /// <summary>The <c>-D</c> stream refused a response line (exit 23, BL-1138).</summary>
    /// <param name="passed">The length of the refused line, its line end included.</param>
    /// <returns>The message to report.</returns>
    internal static string HeaderWriteFailed(int passed) =>
        string.Create(CultureInfo.InvariantCulture, $"client returned ERROR on write of {passed} bytes");

    /// <summary>
    /// Tells whether curl 8.21.0's <c>-v</c> writes <paramref name="message" /> as a <c>*</c>
    /// line when the transfer fails with it (BL-559). It does for every message it formats
    /// itself, a TLS failure's included, and not for <see cref="MalformedUrl" />,
    /// <see cref="LoginDenied" />, <see cref="RemoteFileNotFound" />,
    /// <see cref="QuoteCommandFailed" />, <see cref="WeirdServerReply" />,
    /// <see cref="ResponseLineTooLarge" /> and <see cref="UploadFailed" />, which are only the
    /// exit code's own text.
    /// </summary>
    /// <param name="message">The failure's message.</param>
    /// <returns><see langword="true" /> when the message is written.</returns>
    internal static bool IsWrittenByVerbose(string message) => !ExitCodeTextOnly.Contains(message);

    /// <summary>The failure messages <see cref="IsWrittenByVerbose" /> says <c>-v</c> does not write.</summary>
    private static readonly FrozenSet<string> ExitCodeTextOnly = FrozenSet.ToFrozenSet(
        [MalformedUrl, LoginDenied, RemoteFileNotFound, QuoteCommandFailed, WeirdServerReply, ResponseLineTooLarge, UploadFailed, ReceiveFailureText],
        StringComparer.Ordinal);

    /// <summary>
    /// <c>--connect-timeout</c> passed before the session was open (exit 28), curl 8.22.0's text,
    /// <paramref name="milliseconds" /> counted from the start of the request (BL-3532).
    /// </summary>
    /// <param name="milliseconds">The time since the request started.</param>
    /// <returns>The message.</returns>
    internal static string OperationTimedOut(long milliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {milliseconds} milliseconds with 0 bytes received");
}

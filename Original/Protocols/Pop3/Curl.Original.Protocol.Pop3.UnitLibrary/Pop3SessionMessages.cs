using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// The messages curl 8.21.0 prints when a POP3 session fails, each measured with
/// <c>Record-CurlExchange.ps1 -Pop3</c> (BL-547, BL-548, BL-549).
/// </summary>
internal static class Pop3SessionMessages
{
    /// <summary>The user name or password held a byte below 0x20 (exit 43), curl 8.22.0's text (BL-2177).</summary>
    internal const string CredentialsHaveControlCode = "control code detected in credentials";

    /// <summary>
    /// The server closed the connection before a reply was complete (exit 56), with the errno of this
    /// platform's curl: <see cref="ResponseReadingFailedWithErrno" /> for the running operating system.
    /// </summary>
    internal static readonly string ResponseReadingFailed =
        ResponseReadingFailedWithErrno(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS());

    /// <summary>The message of a reply or response cut short: curl's <c>Recv failure: &lt;words&gt;</c> for a read that failed with a socket error, else <see cref="ResponseReadingFailed" /> (STD-414).</summary>
    /// <param name="failure">What the read threw, or <see langword="null" /> for a clean close.</param>
    /// <returns>The message.</returns>
    internal static string ResponseMissing(IOException? failure) =>
        (failure is null ? null : CurlSocketErrorText.ReceiveFailure(failure)) ?? ResponseReadingFailed;

    /// <summary>
    /// The text curl prints when a reply cannot be read: curl formats whatever <c>errno</c> holds, which
    /// is 0 on Windows (Schannel build) and the <c>EINPROGRESS</c> left by the non-blocking connect on
    /// the OpenSSL builds: 115 on Linux, measured with curl 8.23.0 for POP3 (BL-6473, as SMTP in BL-6456), and 36 on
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

    /// <summary>
    /// A write to the connection failed with no socket error in it (exit 55, BL-1252); curl prints
    /// it without a <c>-v</c> line of its own.
    /// </summary>
    internal const string SendFailed = "Failed sending data to the peer";

    /// <summary>A read of the message body failed with no socket error in it (exit 56, STD-412), curl's own text for the exit code.</summary>
    internal const string ReceiveFailed = "Failure when receiving data from the peer";

    /// <summary>A response line reached 65536 bytes (exit 100).</summary>
    internal const string ResponseLineTooLarge = "A value or data field grew larger than allowed";

    /// <summary>A response line held a NUL byte (exit 8, BL-1120).</summary>
    internal const string NulByteInLine = "NUL byte in server response line";

    /// <summary>The greeting was not <c>+OK</c> (exit 8).</summary>
    internal const string UnexpectedResponse = "Got unexpected pop3-server response";

    /// <summary><c>--ssl-reqd</c> and <c>CAPA</c> did not advertise <c>STLS</c>, or was refused (exit 64).</summary>
    internal const string StlsNotSupported = "STLS not supported.";

    /// <summary><c>--ssl-reqd</c> and <c>STLS</c> was answered with something other than <c>+OK</c> (exit 64).</summary>
    internal const string StartTlsDenied = "STARTTLS denied";

    /// <summary><c>LIST</c> or <c>RETR</c> was answered with something other than <c>+OK</c> (exit 8, BL-549).</summary>
    internal const string WeirdServerReply = "Weird server reply";
    internal const string BodyEndedBeforeEndMarker = "POP3 response ended before the end-of-body marker";

    /// <summary>
    /// The exit 63 message for a body that ran past <c>--max-filesize</c>, as curl 8.21.0's
    /// <c>cw_download_write</c> formats it: <c>Exceeded the maximum allowed file size (3) with 3 bytes</c>
    /// (BL-1291).
    /// </summary>
    /// <param name="maxFileSize">The limit.</param>
    /// <param name="written">The body bytes written before the transfer stopped.</param>
    /// <returns>The message to report.</returns>
    internal static string MaxFileSizeExceeded(long maxFileSize, long written) =>
        string.Create(CultureInfo.InvariantCulture, $"Exceeded the maximum allowed file size ({maxFileSize}) with {written} bytes");

    /// <summary>
    /// The message for a body piece the output refused (exit 23, STD-547).
    /// </summary>
    /// <param name="passed">The bytes passed to the output.</param>
    /// <param name="returned">The bytes of those the output accepted before it failed.</param>
    /// <returns>The message to report.</returns>
    internal static string OutputWriteFailed(int passed, int returned) =>
        string.Create(CultureInfo.InvariantCulture, $"Failure writing output to destination, passed {passed} returned {returned}");

    /// <summary>The URL's message id decodes to a byte below 0x20 (exit 3, BL-549).</summary>
    internal const string UrlMalformed = "URL using bad/illegal format or missing URL";

    /// <summary>
    /// A SASL exchange failed, or no way of logging in was possible (exit 67, BL-548).
    /// </summary>
    internal const string LoginDenied = "Login denied";

    /// <summary>
    /// The <c>-v</c> line written before <see cref="LoginDenied" /> when no way of logging in
    /// was possible and <c>CAPA</c> listed no SASL mechanism curl knows, or was refused (BL-810).
    /// </summary>
    internal const string NoSaslMechanismOffered = "SASL: no auth mechanism was offered or recognized";

    /// <summary>
    /// The <c>-v</c> line written before <see cref="LoginDenied" /> when no way of logging in
    /// was possible although <c>CAPA</c> listed a SASL mechanism curl knows (BL-810).
    /// </summary>
    internal const string NoSaslMechanismOverlap = "SASL: no overlap between offered and configured auth mechanisms";

    /// <summary>
    /// The <c>-v</c> line written before <see cref="LoginDenied" /> when mechanisms were offered
    /// and allowed but none could be chosen, each then explained by the lines below (BL-810,
    /// BL-1221).
    /// </summary>
    internal const string NoSaslMechanismSelectable = "SASL: no auth mechanism offered could be selected";

    /// <summary>
    /// The <c>-v</c> line naming a mechanism, <c>{0}</c>, that was offered and allowed but is
    /// not built in, after <see cref="NoSaslMechanismSelectable" /> (BL-810).
    /// </summary>
    internal const string SaslMechanismNotBuiltIn = "SASL: {0} not builtin";

    /// <summary>
    /// The <c>-v</c> line after <see cref="NoSaslMechanismSelectable" /> when <c>AUTH=EXTERNAL</c>
    /// allowed EXTERNAL but a password was given (BL-1221).
    /// </summary>
    internal const string SaslExternalNotChosenWithPassword = "SASL: auth EXTERNAL not chosen with password";

    /// <summary>
    /// The <c>-v</c> line naming a bearer mechanism, <c>{0}</c>, that was offered and allowed
    /// without <c>--oauth2-bearer</c>, after <see cref="NoSaslMechanismSelectable" /> (BL-1221).
    /// </summary>
    internal const string SaslMechanismMissingBearer = "SASL: {0} is missing CURLOPT_XOAUTH2_BEARER";

    /// <summary>
    /// The <c>-v</c> line naming a mechanism, <c>{0}</c>, that was offered and allowed with an
    /// empty user name, after <see cref="NoSaslMechanismSelectable" /> (BL-1221).
    /// </summary>
    internal const string SaslMechanismMissingUserName = "SASL: {0} is missing username";

    /// <summary>
    /// <c>USER</c> or <c>PASS</c> was refused; <c>{0}</c> is <c>-</c> for <c>-ERR</c>, <c>*</c>
    /// for another <c>+</c> line (exit 67, BL-548).
    /// </summary>
    internal const string AccessDenied = "Access denied. {0}";

    /// <summary>
    /// <c>APOP</c> was refused; <c>{0}</c> is 45 for <c>-ERR</c>, 42 for another <c>+</c> line
    /// (exit 67, BL-548).
    /// </summary>
    internal const string AuthenticationFailed = "Authentication failed: {0}";

    /// <summary>
    /// Every SASL mechanism tried was cancelled with <c>*</c> over a challenge that was not
    /// base64, and neither <c>APOP</c> nor <c>USER</c>/<c>PASS</c> was possible (exit 67,
    /// BL-1222).
    /// </summary>
    internal const string AuthenticationCancelled = "Authentication cancelled";

    /// <summary>
    /// Tells whether curl 8.21.0's <c>-v</c> writes <paramref name="message" /> as a <c>*</c>
    /// line when the transfer fails with it (BL-552). It does for every message it formats
    /// itself, a TLS failure's included, and not for <see cref="WeirdServerReply" />,
    /// <see cref="UrlMalformed" />, <see cref="LoginDenied" />, <see cref="ResponseLineTooLarge" />,
    /// <see cref="SendFailed" /> and <see cref="ReceiveFailed" />, which are only the exit code's own text.
    /// </summary>
    /// <param name="message">The failure's message.</param>
    /// <returns><see langword="true" /> when the message is written.</returns>
    internal static bool IsWrittenByVerbose(string message) =>
        Array.IndexOf(MessagesThatAreOnlyTheExitCodesOwnText, message) < 0;

    private static readonly string[] MessagesThatAreOnlyTheExitCodesOwnText = [WeirdServerReply, UrlMalformed, LoginDenied, ResponseLineTooLarge, SendFailed, ReceiveFailed];

    /// <summary>
    /// <c>--connect-timeout</c> passed before the session was open (exit 28), curl 8.22.0's text,
    /// <paramref name="milliseconds" /> counted from the start of the request (BL-3532).
    /// </summary>
    /// <param name="milliseconds">The time since the request started.</param>
    /// <returns>The message.</returns>
    internal static string OperationTimedOut(long milliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {milliseconds} milliseconds with 0 bytes received");
}

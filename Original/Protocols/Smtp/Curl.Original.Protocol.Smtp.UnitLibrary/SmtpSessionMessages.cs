using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// The messages curl 8.21.0 prints when an SMTP session fails to open or to send its
/// message, each measured with <c>Record-CurlExchange.ps1 -Smtp</c> (BL-540, BL-542).
/// </summary>
internal static class SmtpSessionMessages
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
    /// the OpenSSL builds: 115 on Linux, measured with curl 8.23.0 (BL-6456, STD-322; it supersedes
    /// ADR-0976's <c>errno: 0</c> on every platform), and 36 on macOS, its value there, not measured.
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
    /// A write to the connection failed with no socket error in it (exit 55, BL-1243); curl prints
    /// it without a <c>-v</c> line of its own.
    /// </summary>
    internal const string SendFailed = "Failed sending data to the peer";

    /// <summary>A reply line reached 65536 bytes (exit 100).</summary>
    internal const string ReplyLineTooLarge = "A value or data field grew larger than allowed";

    /// <summary>Dot-stuffing would grow an upload of size <see cref="long.MaxValue" /> past what the size holds (exit 120, BL-6772).</summary>
    internal const string UploadTooLarge = "A value or data field grew larger than allowed";

    /// <summary>
    /// A <c>--mail-from</c>, <c>--mail-auth</c> or <c>--mail-rcpt</c> address held a CR or LF
    /// (exit 43), curl 8.22.0's text (BL-2162); for a <c>VRFY</c> address too (BL-2177).
    /// </summary>
    internal const string AddressHasLineBreak = "Refusing to send email address with a CR or LF";

    /// <summary>A reply line held a NUL byte (exit 8, BL-1121).</summary>
    internal const string NulByteInResponseLine = "NUL byte in server response line";

    /// <summary>The URL's path decoded to a control character (exit 3).</summary>
    internal const string MalformedUrl = "URL using bad/illegal format or missing URL";

    /// <summary><c>--ssl-reqd</c> and the <c>EHLO</c> reply did not advertise <c>STARTTLS</c> (exit 64).</summary>
    internal const string StartTlsNotSupported = "STARTTLS not supported.";

    /// <summary>
    /// <c>AUTH</c> was offered but no mechanism could be used, or the server refused the
    /// exchange (exit 67, BL-541).
    /// </summary>
    internal const string LoginDenied = "Login denied";

    /// <summary>
    /// Every mechanism tried was cancelled with <c>*</c> over a challenge that was not base64,
    /// and none is left to try (exit 67, BL-774).
    /// </summary>
    internal const string AuthenticationCancelled = "Authentication cancelled";

    /// <summary>
    /// The reply to the end of the message was not 250 (exit 8, BL-542); <c>-v</c> writes no
    /// line for it and leaves the connection intact (BL-1297).
    /// </summary>
    internal const string WeirdServerReply = "Weird server reply";

    /// <summary>
    /// <c>MAIL</c> or <c>RCPT</c> was answered with something other than 2xx, or <c>DATA</c>
    /// with something other than 354 (exit 55, BL-542), such as <c>RCPT failed: 550</c>; or,
    /// as <c>Command failed: 550</c>, a <c>VRFY</c>, <c>HELP</c> or <c>-X</c> command was
    /// refused (exit 8, BL-543).
    /// </summary>
    internal static string CommandFailed(string command, int code) =>
        string.Create(CultureInfo.InvariantCulture, $"{command} failed: {code}");

    /// <summary>
    /// Under <c>--mail-rcpt-allowfails</c> every <c>RCPT</c> was refused, the last with
    /// <paramref name="code" /> (exit 55, BL-544).
    /// </summary>
    internal static string EveryRecipientRefused(int code) =>
        string.Create(CultureInfo.InvariantCulture, $"RCPT failed: {code} (last error)");

    /// <summary>
    /// The replies of a session with no message passed <c>--max-filesize</c> (exit 63, BL-1386),
    /// such as <c>Exceeded the maximum allowed file size (10) with 10 bytes</c>.
    /// </summary>
    internal static string MaxFileSizeExceeded(long maxFileSize, long written) =>
        string.Create(CultureInfo.InvariantCulture, $"Exceeded the maximum allowed file size ({maxFileSize}) with {written} bytes");

    /// <summary>The greeting was not a 2xx reply (exit 8).</summary>
    internal static string UnexpectedResponse(int code) =>
        string.Create(CultureInfo.InvariantCulture, $"Got unexpected smtp-server response: {code}");

    /// <summary><c>HELO</c>, or <c>EHLO</c> under <c>--ssl-reqd</c> before TLS, was refused (exit 9).</summary>
    internal static string RemoteAccessDenied(int code) =>
        string.Create(CultureInfo.InvariantCulture, $"Remote access denied: {code}");

    /// <summary><c>--ssl-reqd</c> and <c>STARTTLS</c> was answered with something other than 220 (exit 64).</summary>
    internal static string StartTlsDenied(int code) =>
        string.Create(CultureInfo.InvariantCulture, $"STARTTLS denied, code {code}");

    /// <summary>
    /// <c>--connect-timeout</c> passed before the session was open (exit 28), curl 8.22.0's text,
    /// <paramref name="milliseconds" /> counted from the start of the request (BL-3532).
    /// </summary>
    /// <param name="milliseconds">The time since the request started.</param>
    /// <returns>The message.</returns>
    internal static string OperationTimedOut(long milliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {milliseconds} milliseconds with 0 bytes received");
}

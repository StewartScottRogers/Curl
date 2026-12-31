using System.Collections.Frozen;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The one place the message for a failed TLS handshake is written: the text curl prints
/// after <c>curl: (NN) </c> for exit 35, exit 43, exit 58, exit 59, exit 60, exit 77, exit 82 and exit 90, in the two builds ADR-0009
/// reproduces, the Schannel build of curl on Windows and the OpenSSL build elsewhere.
/// </summary>
/// <remarks>
/// Every exit 60 is followed, in both builds, by the <c>More details here</c> help block;
/// curl's command-line tool prints it, not libcurl, so it is not part of these messages.
/// </remarks>
internal static class TlsFailureMessages
{
    private const string UnspecifiedVerifyError = "unspecified certificate verification error (1)";

    /// <summary>
    /// The OpenSSL build's exit 60 message for a verification that ends with OpenSSL's error 1
    /// and leaves no certificate to name anything from (ADR-1446, ADR-1452).
    /// </summary>
    internal const string OpenSslUnspecifiedVerificationRefusal = "SSL certificate OpenSSL verify result: " + UnspecifiedVerifyError;

    /// <summary>
    /// The Schannel build's exit 60 message for a chain that ends in an untrusted root, which
    /// <see cref="TlsFailureEcho" /> also reports under <c>-v</c> (BL-1323).
    /// </summary>
    internal const string SchannelUntrustedRoot =
        "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.";

    private const string SchannelCaCertificateFileAnchorsNothing =
        "schannel: the certificate or certificate chain is based on an untrusted root";

    // With --cacert curl's Schannel build builds the chain itself and names the first of
    // these trust errors it finds, in this order (BL-150, measured; BL-368).
    private const string SchannelChainNotTimeValid =
        "schannel: this certificate or one of the certificates in the certificate chain is not time valid";

    private const string SchannelChainIncomplete = "schannel: the certificate chain is incomplete";

    internal const string SchannelRevocationStatusUnknown = "schannel: the revocation status is unknown";

    /// <summary>
    /// The Schannel build's message for exit 60 when, with <c>--cacert</c>, a certificate of the
    /// chain is revoked (curl 8.21.0, measured with a revoked stapled OCSP response, BL-3826).
    /// </summary>
    internal const string SchannelChainRevoked =
        "schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked";

    // The Schannel build with --cacert checks the name itself (BL-150, measured): an IP
    // literal against a certificate with no subjectAltName extension, an IP literal against
    // one with it (no message of its own, so libcurl's text for exit 60), and a host name.
    private const string SchannelIpAddressWithoutAlternativeNames = "schannel: CertFindExtension() returned no extension.";

    // curl has no failf for it, only the generic text of exit 60, so -v never echoes it (STD-443).
    internal const string SchannelIpAddressNotAmongAlternativeNames = "SSL peer certificate or SSH remote key was not OK";

    // Without --cacert, Schannel checks the name and says so with its own status.
    private const string SchannelWrongPrincipal =
        "schannel: SNI or certificate check failed: SEC_E_WRONG_PRINCIPAL (0x80090322) - The target principal name is incorrect.";

    // What curl's Schannel build reports when the connection closes during the handshake,
    // where there is no security status to name.
    private const string SchannelHandshakeNotReceived = "schannel: failed to receive handshake, SSL/TLS connection failed";

    private const string OpenSslErrorStringPrefix = "error:";

    // What the OpenSSL build reports when the server closes mid-handshake (BL-150, measured);
    // .NET sees the end of the stream before OpenSSL does, so no exception carries it.
    private const string OpenSslUnexpectedEof = "error:0A000126:SSL routines::unexpected eof while reading";

    // What the OpenSSL build reports when it refuses the version a ServerHello picked and sends
    // protocol_version itself (measured with curl 8.21.0 on OpenSSL 4.0.0, BL-1950).
    // What OpenSSL 3 reports when the server answers the ClientHello with bytes that are no TLS record.
    private const string OpenSslWrongVersionNumber = "error:0A00010B:SSL routines::wrong version number";

    /// <summary>
    /// What curl 8.22.0 Schannel reports for the same bytes (CGR-224), and what curl 8.23.0's
    /// reports when a certificate the server sent is signed over MD5, MD4 or MD2 (STD-326, BL-6479).
    /// </summary>
    internal const string SchannelInvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    // What curl 8.23.0 Schannel reports for a record with a TLS content type and a major version above 3
    // (measured against a mock server, STD-370).
    private const string SchannelInvalidParameter =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.";

    // How SslStream words a first record that is no TLS record, in the message of the exception chain.
    private const string MalformedFrameNamed = "Cannot determine the frame size or a corrupted frame was received.";

    private const string OpenSslUnsupportedProtocol = "error:0A000102:SSL routines::unsupported protocol";

    /// <summary>
    /// The Schannel build's exit 56 message for a read that finds the connection ended
    /// without <c>close_notify</c> (BL-819, measured; ADR-0221).
    /// </summary>
    internal const string SchannelMissingCloseNotify = "schannel: server closed abruptly (missing close_notify)";

    /// <summary>
    /// The OpenSSL build's exit 56 message for a read that finds the connection ended
    /// without <c>close_notify</c>: curl 8.24.0 words it itself, where curl 8.23.0 printed
    /// <c>SSL_read</c>'s error string for an unexpected end of file (STD-502, measured with
    /// <c>curlimages/curl:8.24.0</c> for an HTTP/1.1 body cut short and for a server that read the
    /// request and closed; BL-819, ADR-0221).
    /// </summary>
    internal const string OpenSslMissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    /// <summary>
    /// The exit 56 message of the build being matched for a read that finds the connection
    /// ended without <c>close_notify</c>.
    /// </summary>
    /// <param name="matchesSchannelBuild"><see langword="true" /> for curl's Schannel build.</param>
    /// <returns><see cref="SchannelMissingCloseNotify" /> or <see cref="OpenSslMissingCloseNotify" />.</returns>
    internal static string MissingCloseNotify(bool matchesSchannelBuild) =>
        matchesSchannelBuild ? SchannelMissingCloseNotify : OpenSslMissingCloseNotify;

    // The text of a read that a fatal alert after the handshake ended (CGR-223): the Schannel
    // build names the security status, the OpenSSL build the alert, which SslStream does not
    // say, so the two a server sends after the handshake are told by the client certificate:
    // none presented is certificate_required, one presented is unknown_ca (the measured pair).
    private const string OpenSslCertificateRequiredAlert = "error:0A00045C:SSL routines::tlsv13 alert certificate required";


    private const string OpenSslUnknownCaAlert = "error:0A000418:SSL routines::tlsv1 alert unknown ca";

    /// <summary>
    /// The exit 56 message for a read that failed because the server sent a fatal alert after
    /// the handshake, or <see langword="null" /> when the failure shows none.
    /// </summary>
    /// <param name="failure">What the read threw.</param>
    /// <param name="matchesSchannelBuild"><see langword="true" /> for curl's Schannel build.</param>
    /// <param name="presentedClientCertificate"><see langword="true" /> when <c>--cert</c> was presented.</param>
    /// <param name="serverRequestedClientCertificate"><see langword="true" /> when the handshake carried a client-certificate request and no plaintext has been read since (STD-192): a socket end is then the Schannel build's aborted receive, a certificate presented or not, verified or not (STD-253, BL-6494).</param>
    /// <param name="isTls12"><see langword="true" /> when the connection is TLS 1.2: an alert that then follows a client-certificate request is, in the Schannel build, <c>SEC_E_DECRYPT_FAILURE</c> whatever the alert (BL-7389).</param>
    /// <returns>The message curl prints, or <see langword="null" />.</returns>
    internal static string? AlertReadFailure(IOException failure, bool matchesSchannelBuild, bool presentedClientCertificate, bool serverRequestedClientCertificate = false, bool isTls12 = false) =>
        matchesSchannelBuild
            ? SchannelAlertReadFailure(failure, serverRequestedClientCertificate, isTls12)
            : OpenSslAlertReadFailure(failure, presentedClientCertificate);

    /// <summary>
    /// The Schannel build's exit 35 message for a read that failed on a handshake message sent once connected, such as a malformed
    /// TLS 1.3 session ticket, or <see langword="null" /> when the failure is another. curl hands the message back to
    /// <c>InitializeSecurityContext</c>, so its failure is worded as the handshake's (measured with curl 8.24.0, BL-7414, ADR-1991).
    /// </summary>
    /// <param name="failure">What the read threw: <c>SslStream</c> wraps the handshake's own exception in it.</param>
    /// <returns>The message curl prints, or <see langword="null" />.</returns>
    internal static string? SchannelHandshakeMessageReadFailure(IOException failure) =>
        FindInnerException<AuthenticationException>(failure) is not null && FindSecurityStatus(failure) is not null
            ? SchannelStatusOrAlertFailure(failure)
            : InternalExceptionStatusLine(failure);

    /// <summary>
    /// Tells whether curl 8.23.0's Schannel build would have lost the alert this read decrypted to a reset
    /// that follows it: verifying the server, curl reads only after the chain was judged and the request
    /// sent, so a TLS 1.3 server that refuses the client certificate and resets the socket at once (a Python
    /// <c>ssl</c> server) has had the alert discarded by then, and curl prints the aborted receive, where a
    /// server that closes gracefully leaves the alert to be read (STD-253, BL-6494; measured). Curl reads
    /// sooner, so the caller, when this is <see langword="true" />, waits for how the connection ends.
    /// </summary>
    /// <param name="failure">What the read threw.</param>
    /// <param name="matchesSchannelBuild"><see langword="true" /> for curl's Schannel build.</param>
    /// <param name="insideTlsTunnel"><see langword="true" /> inside an HTTPS proxy's TLS tunnel, where curl names the alert's status (BL-7607).</param>
    /// <param name="serverRequestedClientCertificate"><see langword="true" /> when the handshake carried a client-certificate request and no plaintext has been read since.</param>
    /// <param name="peerVerified"><see langword="true" /> unless <c>--insecure</c>, under which curl is already reading when the alert comes (BL-6440).</param>
    /// <returns><see langword="true" /> when a reset after the alert makes the read text <see cref="SchannelAbortedReadFailure" />.</returns>
    internal static bool AlertIsLostToAFollowingReset(IOException failure, bool matchesSchannelBuild, bool insideTlsTunnel, bool serverRequestedClientCertificate, bool peerVerified) =>
        matchesSchannelBuild && peerVerified && serverRequestedClientCertificate && !insideTlsTunnel && FindSecurityStatus(failure) is not null;

    /// <summary>The Schannel build's exit 56 text for a read the hand-built client saw a server alert end (BL-5330).</summary>
    /// <param name="peerVerified"><see langword="true" /> unless <c>--insecure</c>: with the server certificate verified, curl 8.23.0 Schannel reports the read as aborted instead (STD-253, measured against <c>openssl s_server -tls1_3 -Verify 1</c>).</param>
    /// <returns>The message curl prints.</returns>
    internal static string SchannelHandBuiltAlertReadFailure(bool peerVerified) =>
        peerVerified
            ? SchannelAbortedReadFailure
            : SchannelFatalAlertReceived.Replace("next InitializeSecurityContext failed", "failed to read data from server", StringComparison.Ordinal);

    // The text follows what the read delivered (STD-253, BL-6390): an alert record Schannel decrypted
    // is its security status, as curl's schannel_recv prints any DecryptMessage failure; a socket the
    // server aborted after refusing the certificate (none presented, or one it did not trust) is the
    // aborted receive, before the alert could be read, verified or not: under -k a read is already waiting when the alert comes, so the
    // reset discards it only once it was read, as curl's does (BL-6440, ConnectionStream.StartReadAhead).
    // Inside a proxy's TLS tunnel curl names the status too (BL-7607; measured, curl 8.24.0).
    private static string? SchannelAlertReadFailure(IOException failure, bool certificateRequestedBeforeAnyPlaintext, bool isTls12)
    {
        var status = FindSecurityStatus(failure);
        if (status is not null)
        {
            return certificateRequestedBeforeAnyPlaintext && isTls12 ? SchannelTls12RefusalReadFailure : SchannelStatusReadFailure(status);
        }

        return EndedBySocketAfterRefusal(failure, certificateRequestedBeforeAnyPlaintext) ? SchannelAbortedReadFailure : null;
    }

    // curl 8.24.0 over TLS 1.2, against a server that refuses the client certificate, or the want of one, once the handshake
    // is over (.NET's validation callback), whichever alert it sends (measured, BL-7389; with --cert from a file, BL-7630).
    internal const string SchannelTls12RefusalReadFailure =
        "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.";

    /// <summary>Gets the Schannel build's exit 56 text for a receive the server's reset aborted.</summary>
    internal static string SchannelAbortedReadFailure => "Recv failure: " + SchannelSocketErrorTexts[SocketError.ConnectionAborted];

    /// <summary>
    /// Gives the Schannel build's text for a refused handshake's receive on a connection that has or has not sent anything.
    /// Winsock aborts a connection whose own bytes the server's reset refused; with nothing sent, as when an <c>imaps</c>
    /// client waits for the greeting, the receive is only reset (measured with curl 8.24.0, BL-7631).
    /// </summary>
    /// <param name="text">The text worked out for the failed read.</param>
    /// <param name="sentAnything">Whether anything was written on the TLS connection.</param>
    /// <returns><paramref name="text" />, or <c>Recv failure: Connection was reset</c> for an aborted receive with nothing sent.</returns>
    internal static string SchannelReceiveTextAfter(string text, bool sentAnything) =>
        !sentAnything && text == SchannelAbortedReadFailure ? "Recv failure: " + SchannelSocketErrorTexts[SocketError.ConnectionReset] : text;

    /// <summary>Tells whether <paramref name="text" /> is a failed receive, which the reader writes under <c>-v</c> itself.</summary>
    /// <param name="text">The failed read's text.</param>
    /// <returns><see langword="true" /> for a <c>Recv failure:</c> text.</returns>
    internal static bool IsReceiveFailure(string text) => text.StartsWith("Recv failure: ", StringComparison.Ordinal);

    // DecryptMessage's status as curl prints a failed read: the alert Schannel decrypted is ILLEGAL_MESSAGE, whose own text
    // replaces the system's; a record it could not decrypt, garbage or oversized, is DECRYPT_FAILURE with the system's text
    // (STD-497, measured with curl 8.23.0 against an application data record of 32 and of 0x4801 bytes).
    private static string SchannelStatusReadFailure(Win32Exception status)
    {
        var code = status.NativeErrorCode;
        return code is SecEIllegalMessage
            ? SchannelFatalAlertReceived.Replace("next InitializeSecurityContext failed", "failed to read data from server", StringComparison.Ordinal)
            : $"schannel: failed to read data from server: {SecurityStatusNames.GetValueOrDefault(code, "Unknown error")} (0x{code:x8}) - {status.Message}";
    }

    // A server that requested a certificate and refused the one sent, or the want of one, ends the read with its alert, which
    // SslStream may surface as the socket abort or reset that follows it (STD-192, BL-5860).
    private static bool EndedBySocketAfterRefusal(IOException failure, bool certificateRequestedBeforeAnyPlaintext) =>
        certificateRequestedBeforeAnyPlaintext
        && FindInnerException<SocketException>(failure)?.SocketErrorCode is SocketError.ConnectionAborted or SocketError.ConnectionReset;

    private static string? OpenSslAlertReadFailure(IOException failure, bool presentedClientCertificate)
    {
        if (failure.InnerException is null || FindInnerException<SocketException>(failure) is not null)
        {
            return null;
        }

        var reason = OpenSslErrorStringIn(failure) is { } named
            ? OpenSslReadError(named)
            : presentedClientCertificate ? OpenSslUnknownCaAlert : OpenSslCertificateRequiredAlert;
        return OpenSslReadFailureOf(reason);
    }

    // The error string OpenSSL gave, as .NET on Linux carries it in the exception chain: a record that fails to decrypt is
    // OpenSSL's own "decryption failed or bad record mac", which curl prints as it stands (STD-497). Without one, the
    // alert is guessed from the client certificate, the measured pair.
    private static string? OpenSslErrorStringIn(Exception failure)
    {
        for (Exception? current = failure; current is not null; current = current.InnerException)
        {
            if (current.Message.StartsWith(OpenSslErrorStringPrefix, StringComparison.Ordinal))
            {
                return InCurlsAlertWords(current.Message);
            }
        }

        return null;
    }

    // An OpenSSL before the 3.5.10 of curl 8.24.0 says "sslv3 alert ..." for the alerts it calls "ssl/tls alert ..." (BL-7095, ADR-1982).
    private static string InCurlsAlertWords(string openSslError) => openSslError.Replace("::sslv3 alert ", "::ssl/tls alert ", StringComparison.Ordinal);

    // .NET's OpenSSL refuses an oversized record with "packet length too long"; curl's OpenSSL refuses an encrypted one,
    // which every record is once the handshake is over, with "encrypted length too long" (STD-497, measured).
    private static string OpenSslReadError(string openSslError) =>
        openSslError.StartsWith(OpenSslPacketLengthTooLongCode, StringComparison.Ordinal) ? OpenSslEncryptedLengthTooLong : openSslError;

    private const string OpenSslPacketLengthTooLongCode = "error:0A0000C6:";

    private const string OpenSslEncryptedLengthTooLong = "error:0A000096:SSL routines::encrypted length too long";

    // Before the handshake is over every record is in the clear, and an oversized one is "data length too long" (STD-497, measured).
    private const string OpenSslDataLengthTooLong = "error:0A000092:SSL routines::data length too long";

    // What the OpenSSL build reports when the first record is an SSLv2-format header, which is no handshake message it expects (STD-497, measured).
    private const string OpenSslUnexpectedMessage = "error:0A0000F4:SSL routines::unexpected message";

    // What the OpenSSL build reports when the server's close_notify ends the handshake: OpenSSL has no error on its queue (STD-497, measured).
    private const string OpenSslEmptyErrorQueue = "error:00000000:lib(0)::reason(0)";

    // How .NET on Linux words the handshake that ended on the server's close_notify.
    private const string OpenSslZeroReturnNamed = "SSL_ERROR_ZERO_RETURN";

    /// <summary>
    /// The <c>-v</c> line the OpenSSL build ends a handshake with that the server's <c>close_notify</c> ended (measured with
    /// curl 8.24.0, STD-497).
    /// </summary>
    /// <param name="host">The server's host.</param>
    /// <param name="port">The server's port.</param>
    /// <returns>The line, which ends in a space.</returns>
    internal static string OpenSslHandshakeEndedByCloseNotify(string host, int port) =>
        string.Create(CultureInfo.InvariantCulture, $"OpenSSL SSL_connect: {OpenSslZeroReturnNamed} in connection to {host}:{port} ");

    /// <summary>
    /// The <c>-v</c> line the OpenSSL build writes for a read the server ended without <c>close_notify</c>, ahead of
    /// <see cref="OpenSslMissingCloseNotify" /> (measured with curl 8.24.0, STD-497).
    /// </summary>
    internal const string OpenSslUnexpectedEofReadFailure =
        "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000126:SSL routines::unexpected eof while reading";
    // The SEC_E_* and SEC_I_* names curl's Schannel build prints for a security status; any other is
    // "Unknown error", as curl's own table falls back to. A warning close_notify during the handshake
    // is SEC_I_CONTEXT_EXPIRED (STD-340, measured with curl 8.23.0).
    private static readonly FrozenDictionary<int, string> SecurityStatusNames = new Dictionary<int, string>
    {
        [0x00090317] = "SEC_I_CONTEXT_EXPIRED",
        [unchecked((int)0x80090300)] = "SEC_E_INSUFFICIENT_MEMORY",
        [unchecked((int)0x80090301)] = "SEC_E_INVALID_HANDLE",
        [unchecked((int)0x80090302)] = "SEC_E_UNSUPPORTED_FUNCTION",
        [unchecked((int)0x80090303)] = "SEC_E_TARGET_UNKNOWN",
        [unchecked((int)0x80090304)] = "SEC_E_INTERNAL_ERROR",
        [unchecked((int)0x80090308)] = "SEC_E_INVALID_TOKEN",
        [unchecked((int)0x8009030C)] = "SEC_E_LOGON_DENIED",
        [unchecked((int)0x8009030E)] = "SEC_E_NO_CREDENTIALS",
        [unchecked((int)0x8009030F)] = "SEC_E_MESSAGE_ALTERED",
        [unchecked((int)0x80090318)] = "SEC_E_INCOMPLETE_MESSAGE",
        [unchecked((int)0x80090321)] = "SEC_E_BUFFER_TOO_SMALL",
        [unchecked((int)0x80090322)] = "SEC_E_WRONG_PRINCIPAL",
        [unchecked((int)0x80090325)] = "SEC_E_UNTRUSTED_ROOT",
        [unchecked((int)0x80090326)] = "SEC_E_ILLEGAL_MESSAGE",
        [unchecked((int)0x80090327)] = "SEC_E_CERT_UNKNOWN",
        [unchecked((int)0x80090328)] = "SEC_E_CERT_EXPIRED",
        [unchecked((int)0x80090330)] = "SEC_E_DECRYPT_FAILURE",
        [unchecked((int)0x80090331)] = "SEC_E_ALGORITHM_MISMATCH",
        [unchecked((int)0x80092010)] = "CRYPT_E_REVOKED",
    }.ToFrozenDictionary();

    // A socket error during the handshake is curl's "Recv failure: " and the error as each
    // build names it: its own Winsock table in the Schannel build, strerror in the OpenSSL
    // build (BL-369, measured; ADR-0088). Any other socket error's own message stands in.
    private static readonly FrozenDictionary<SocketError, string> SchannelSocketErrorTexts = new Dictionary<SocketError, string>
    {
        [SocketError.ConnectionReset] = "Connection was reset",
        [SocketError.ConnectionAborted] = "Connection was aborted",
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<SocketError, string> OpenSslSocketErrorTexts = new Dictionary<SocketError, string>
    {
        [SocketError.ConnectionReset] = "Connection reset by peer",
    }.ToFrozenDictionary();

    // OpenSSL's X509_verify_cert_error_string for each --crlfile refusal. 3, 8 and 23 were
    // measured with curl 8.18.0's OpenSSL 3.5.5 build (BL-609); the others are OpenSSL's table.
    private static readonly FrozenDictionary<long, string> OpenSslRevocationListErrorTexts = new Dictionary<long, string>
    {
        [OpenSslVerifyResult.UnableToGetIssuerCertificate] = "unable to get issuer certificate",
        [OpenSslVerifyResult.UnableToGetCertificateRevocationList] = "unable to get certificate CRL",
        [OpenSslVerifyResult.CertificateRevocationListSignatureFailure] = "CRL signature failure",
        [OpenSslVerifyResult.CertificateRevocationListNotYetValid] = "CRL is not yet valid",
        [OpenSslVerifyResult.CertificateRevocationListHasExpired] = "CRL has expired",
        [OpenSslVerifyResult.CertificateRevoked] = "certificate revoked",
        [OpenSslVerifyResult.KeyUsageDoesNotIncludeCrlSigning] = "key usage does not include CRL signing",
        [OpenSslVerifyResult.UnhandledCriticalCrlExtension] = "unhandled critical CRL extension",
        [OpenSslVerifyResult.DifferentCrlScope] = "different CRL scope",
    }.ToFrozenDictionary();

    // OpenSSL's X509_verify_cert_error_string for each chain check after trust (BL-5104).
    private static readonly FrozenDictionary<long, string> OpenSslChainCheckErrorTexts = new Dictionary<long, string>
    {
        [OpenSslVerifyResult.CertificateSignatureFailure] = "certificate signature failure",
        [OpenSslVerifyResult.CertificateNotYetValid] = "certificate is not yet valid",
        [OpenSslVerifyResult.CertificateHasExpired] = "certificate has expired",
        [OpenSslVerifyResult.PathLengthExceeded] = "path length constraint exceeded",
        [OpenSslVerifyResult.PermittedSubtreeViolation] = "permitted subtree violation",
        [OpenSslVerifyResult.ExcludedSubtreeViolation] = "excluded subtree violation",
        [OpenSslVerifyResult.UnsupportedNameSyntax] = "unsupported or invalid name syntax",
        [OpenSslVerifyResult.UnsupportedConstraintType] = "unsupported name constraint type",
        [OpenSslVerifyResult.Unspecified] = "unspecified certificate verification error",
        [OpenSslVerifyResult.InvalidCaCertificate] = "invalid CA certificate",
    }.ToFrozenDictionary();

    // OpenSSL's X509_verify_cert_error_string for each security level refusal, measured with curl 8.24.0 (STD-519, BL-6975).
    private static readonly FrozenDictionary<long, string> OpenSslSecurityLevelErrorTexts = new Dictionary<long, string>
    {
        [OpenSslVerifyResult.ServerKeyTooWeak] = "EE certificate key too weak",
        [OpenSslVerifyResult.IssuerKeyTooWeak] = "CA certificate key too weak",
        [OpenSslVerifyResult.SignatureDigestTooWeak] = "CA signature digest algorithm too weak",
    }.ToFrozenDictionary();

    private const int SecEIllegalMessage = unchecked((int)0x80090326);

    private const int SecEUntrustedRoot = unchecked((int)0x80090325);

    private const int SecEWrongPrincipal = unchecked((int)0x80090322);

    // How SslStream names a received protocol_version alert in its AuthenticationException.
    private const string ProtocolVersionAlertNamed = "TLS alert: 'ProtocolVersion'";

    // The status Schannel returns when the server answers with a version below the client's
    // lowest (a TLS 1.0-only server against --tlsv1.1; curl 8.23.0 and openssl s_server -tls1,
    // STD-283, BL-6394).
    private const string SchannelServerVersionBelowMinimum =
        "schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    // What curl 8.22.0's Schannel build reports for --tls-max 1.2 against a TLS 1.3-only
    // server (BL-3235's tls-max-1.2-vs-1.3 case, BL-3292).
    private const string SchannelUnsupportedFunction =
        "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported";

    // What curl's Schannel build reports when the server sends a fatal alert during the
    // handshake (measured against a handshake_failure alert, ADR-0140), and for every
    // SEC_E_ILLEGAL_MESSAGE, whose system text curl's schannel.c replaces with its own
    // (BL-3235's tls12-server-tls13only and badssl cases, BL-3292).
    private const string SchannelFatalAlertReceived =
        "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    // OpenSSL 3's reason strings for an alert, each its reason code 1000 plus the alert
    // (ssl/ssl_err.c): handshake_failure (ADR-0140), protocol_version (BL-502) and
    // unknown_psk_identity (BL-712, an SRP server that does not know the user) measured. curl 8.24.0's
    // OpenSSL 3.5.10 words the SSLv3 alerts (10 to 47) "ssl/tls alert ...", not "sslv3 alert ..." as the
    // OpenSSL 3.5.5 of curl 8.18.0 did; measured by sending every alert to curl 8.24.0 (STD-434, BL-6911).
    private static readonly FrozenDictionary<TlsAlertDescription, string> OpenSslAlertReasons = new Dictionary<TlsAlertDescription, string>
    {
        [TlsAlertDescription.UnexpectedMessage] = "ssl/tls alert unexpected message",
        [TlsAlertDescription.BadRecordMac] = "ssl/tls alert bad record mac",
        [TlsAlertDescription.RecordOverflow] = "tlsv1 alert record overflow",
        [TlsAlertDescription.HandshakeFailure] = "ssl/tls alert handshake failure",
        [TlsAlertDescription.BadCertificate] = "ssl/tls alert bad certificate",
        [TlsAlertDescription.UnsupportedCertificate] = "ssl/tls alert unsupported certificate",
        [TlsAlertDescription.CertificateRevoked] = "ssl/tls alert certificate revoked",
        [TlsAlertDescription.CertificateExpired] = "ssl/tls alert certificate expired",
        [TlsAlertDescription.CertificateUnknown] = "ssl/tls alert certificate unknown",
        [TlsAlertDescription.IllegalParameter] = "ssl/tls alert illegal parameter",
        [TlsAlertDescription.UnknownCa] = "tlsv1 alert unknown ca",
        [TlsAlertDescription.AccessDenied] = "tlsv1 alert access denied",
        [TlsAlertDescription.DecodeError] = "tlsv1 alert decode error",
        [TlsAlertDescription.DecryptError] = "tlsv1 alert decrypt error",
        [TlsAlertDescription.ProtocolVersion] = "tlsv1 alert protocol version",
        [TlsAlertDescription.InsufficientSecurity] = "tlsv1 alert insufficient security",
        [TlsAlertDescription.InternalError] = "tlsv1 alert internal error",
        [TlsAlertDescription.InappropriateFallback] = "tlsv1 alert inappropriate fallback",
        [TlsAlertDescription.UserCanceled] = "tlsv1 alert user cancelled",
        [TlsAlertDescription.MissingExtension] = "tlsv13 alert missing extension",
        [TlsAlertDescription.UnsupportedExtension] = "tlsv1 unsupported extension",
        [TlsAlertDescription.UnrecognizedName] = "tlsv1 unrecognized name",
        [TlsAlertDescription.UnknownPskIdentity] = "tlsv1 alert unknown psk identity",
        [TlsAlertDescription.BadCertificateStatusResponse] = "tlsv1 bad certificate status response",
        [TlsAlertDescription.CertificateRequired] = "tlsv13 alert certificate required",
        [TlsAlertDescription.NoApplicationProtocol] = "tlsv1 alert no application protocol",
    }.ToFrozenDictionary();

    /// <summary>
    /// The OpenSSL build's exit 56 message for a read the hand-built client saw the server's fatal alert end:
    /// <c>SSL_read</c>'s error string for the alert, reason code 1000 plus the alert, as
    /// <see cref="OpenSslHandBuiltHandshakeFailure" /> names it, e.g. <c>OpenSSL SSL_read: OpenSSL/3.5.5:
    /// error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0</c> after a post-handshake
    /// certificate request went unanswered (measured with curl 8.23.0, STD-401).
    /// </summary>
    /// <param name="alert">The alert the server sent.</param>
    /// <returns>The message curl prints.</returns>
    internal static string OpenSslHandBuiltAlertReadFailure(TlsAlertDescription alert)
    {
        var reason = 1000 + (int)alert;
        var text = OpenSslAlertReasons.GetValueOrDefault(alert, $"reason({reason})");
        return $"OpenSSL SSL_read: OpenSSL/3.5.5: error:{0x0A000000 | reason:X8}:SSL routines::{text}, errno 0";
    }

    /// <summary>
    /// The OpenSSL build's exit 56 message for a record the client itself refused after the
    /// handshake, by the alert it sends for it, or <see langword="null" /> for an alert whose text
    /// is unmeasured (measured with curl 8.24.0 on OpenSSL 3.5.10, STD-497).
    /// </summary>
    /// <param name="alert">The alert the client sends.</param>
    /// <returns>The message curl prints, or <see langword="null" />.</returns>
    internal static string? OpenSslHandBuiltRecordReadFailure(TlsAlertDescription alert) => alert switch
    {
        TlsAlertDescription.BadRecordMac => OpenSslReadFailureOf(OpenSslUndecryptableRecord),
        TlsAlertDescription.RecordOverflow => OpenSslReadFailureOf(OpenSslEncryptedLengthTooLong),
        _ => null,
    };

    /// <summary>
    /// The OpenSSL build's exit 56 message for what the client itself refused after the handshake: a record, as its
    /// cipher suite has it (measured with curl 8.24.0 on OpenSSL 3.5.10, BL-7360) or <see cref="OpenSslHandBuiltRecordReadFailure" />
    /// words it, or a handshake message its header shows to be out of place or too long, or one that is wrong inside (measured
    /// with curl 8.24.0 on OpenSSL 4.1.1, BL-7327, BL-7346).
    /// </summary>
    /// <param name="refusal">The alert the client sent, and why.</param>
    /// <returns>The message curl prints, or <see langword="null" /> when it is unmeasured.</returns>
    internal static string? OpenSslHandBuiltRefusalReadFailure(TlsAlertException refusal)
    {
        if (refusal.ReadFault is { } fault)
        {
            return OpenSslReadFailureOf(OpenSslReadFaults[fault]);
        }

        if (!refusal.IsMessageRefusedByHeader)
        {
            return OpenSslHandBuiltRecordReadFailure(refusal.Alert);
        }

        return OpenSslReadFailureOf(refusal.Alert == TlsAlertDescription.IllegalParameter ? OpenSslExcessiveMessageSize : OpenSslUnexpectedMessage);
    }

    private static string OpenSslReadFailureOf(string reason) => $"OpenSSL SSL_read: OpenSSL/3.5.5: {reason}, errno 0";

    /// <summary>
    /// The Schannel build's message for exit 35 when the hand-built client's handshake fails
    /// for a reason other than verification (ADR-0140, "Failures and text"; ADR-0987): the
    /// server closing, or an alert the client sent under a ceiling of TLS 1.0 or 1.1, is
    /// <c>failed to receive handshake</c>; an alert received under that ceiling is
    /// <c>SEC_E_ILLEGAL_MESSAGE</c>'s line when the range offered both TLS 1.0 and TLS 1.1 (and any fatal alert received when the range starts at TLS 1.0 and reaches 1.2 or above, STD-371)
    /// and <c>SEC_E_UNSUPPORTED_FUNCTION</c>'s when it offered one of them (measured against
    /// curl 8.22.0 and <c>openssl s_server</c>); a record that is no TLS record is <c>SEC_E_INVALID_TOKEN</c>; any other
    /// alert the server sent is the status Schannel returns for it (<see cref="SchannelReceivedAlertStatuses" />,
    /// STD-331), and any other is the line Schannel's curl prints for a fatal alert.
    /// </summary>
    /// <param name="failure">Why the hand-built handshake failed.</param>
    /// <param name="minimumVersion">The lowest version the range offered (<c>--tlsv1.x</c>).</param>
    /// <param name="maximumVersion">The highest version the range offered (<c>--tls-max</c>).</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelHandBuiltHandshakeFailure(TlsHandshakeFailure failure, TlsVersion minimumVersion, TlsVersion maximumVersion)
    {
        if (failure.ReceivedMalformedRecord)
        {
            return SchannelMalformedRecordFailure(failure, minimumVersion, maximumVersion);
        }

        if (failure.ReceivedUnacceptableRecord || failure.Origin == TlsHandshakeFailureOrigin.TransportClosed)
        {
            return SchannelHandshakeNotReceived;
        }

        return failure.ServerChoseVersionBelowMinimum
            ? SchannelServerVersionBelowMinimum
            : SchannelHandBuiltAlertFailure(failure, minimumVersion, maximumVersion);
    }

    // A record that is no TLS record is SEC_E_INVALID_TOKEN. One with a TLS content type and a major version above 3 is
    // SEC_E_INVALID_PARAMETER for a handshake record, and SEC_E_ILLEGAL_MESSAGE for an alert record or under a TLS 1.2
    // ceiling; any other malformed record of a TLS content type is SEC_E_ILLEGAL_MESSAGE under a TLS 1.0 minimum
    // (STD-370, STD-407, measured with curl 8.23.0).
    private static string SchannelMalformedRecordFailure(TlsHandshakeFailure failure, TlsVersion minimumVersion, TlsVersion maximumVersion)
    {
        if (failure.ReceivedRecordVersionAboveTls)
        {
            return failure.MalformedRecordContentType == Curl.Tls.TlsContentType.Alert || maximumVersion == TlsVersion.Tls12
                ? SchannelFatalAlertReceived
                : SchannelInvalidParameter;
        }

        return failure.MalformedRecordContentType is not null && minimumVersion == TlsVersion.Tls10
            ? SchannelFatalAlertReceived
            : SchannelInvalidToken;
    }

    // Any other alert, sent or received: its text follows the range the client offered.
    private static string SchannelHandBuiltAlertFailure(TlsHandshakeFailure failure, TlsVersion minimumVersion, TlsVersion maximumVersion) =>
        maximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11
            ? SchannelAlertBelowTls12(failure.Origin, minimumVersion, maximumVersion)
            : failure.Origin == TlsHandshakeFailureOrigin.AlertReceived ? SchannelReceivedAlertFailure(failure, minimumVersion)
            : SchannelFatalAlertReceived;

    // What Schannel returns for an alert the server sent: a warning is named apart from a fatal alert, and
    // a fatal alert with no status of its own is SEC_E_ILLEGAL_MESSAGE (STD-331). A range that starts at
    // TLS 1.0 (with a ceiling of 1.2 or above, which the caller has checked) makes every fatal alert
    // SEC_E_ILLEGAL_MESSAGE (STD-371, measured with curl 8.23.0 for alerts 70 and 48).
    private static string SchannelReceivedAlertFailure(TlsHandshakeFailure failure, TlsVersion minimumVersion) =>
        failure.ServerAlertWasWarning
            ? SchannelReceivedWarningFailure(failure.Alert, minimumVersion)
            : SchannelReceivedFatalAlertFailure(failure.Alert, minimumVersion);

    // Under a TLS 1.0 minimum Schannel returns SEC_E_ILLEGAL_MESSAGE for close_notify too, and keeps the
    // status of no_application_protocol alone (STD-407, measured with curl 8.23.0).
    private static string SchannelReceivedWarningFailure(TlsAlertDescription alert, TlsVersion minimumVersion) =>
        minimumVersion == TlsVersion.Tls10 && alert == TlsAlertDescription.CloseNotify
            ? SchannelFatalAlertReceived
            : SchannelReceivedAlertStatuses.WarningAlertLine(alert) ?? SchannelHandshakeNotReceived;

    private static string SchannelReceivedFatalAlertFailure(TlsAlertDescription alert, TlsVersion minimumVersion) =>
        minimumVersion == TlsVersion.Tls10 && alert != TlsAlertDescription.NoApplicationProtocol
            ? SchannelFatalAlertReceived
            : SchannelReceivedAlertStatuses.FatalAlertLine(alert) ?? SchannelFatalAlertReceived;

    /// <summary>
    /// The exit code of the Schannel build's failed hand-built handshake: a certificate the server's alert
    /// 48 (<c>unknown_ca</c>) names untrusted is <see cref="CurlExitCode.PeerFailedVerification" />, as for
    /// <c>SEC_E_UNTRUSTED_ROOT</c> (STD-331); every other failure is <see cref="CurlExitCode.SslConnectError" />.
    /// </summary>
    /// <param name="failure">Why the hand-built handshake failed.</param>
    /// <param name="minimumVersion">The lowest version the range offered.</param>
    /// <param name="maximumVersion">The highest version the range offered.</param>
    /// <returns>The exit code that goes with <see cref="SchannelHandBuiltHandshakeFailure" />'s message.</returns>
    public static CurlExitCode SchannelHandBuiltHandshakeExitCode(TlsHandshakeFailure failure, TlsVersion minimumVersion, TlsVersion maximumVersion) =>
        SchannelHandBuiltHandshakeFailure(failure, minimumVersion, maximumVersion) == SchannelUntrustedRoot
            ? CurlExitCode.PeerFailedVerification
            : CurlExitCode.SslConnectError;

    // An alert under a TLS 1.0 or 1.1 ceiling (ADR-0987): the client's own keeps BL-502's line,
    // a received one is SEC_E_ILLEGAL_MESSAGE for TLS 1.0 to 1.1 and SEC_E_UNSUPPORTED_FUNCTION
    // for any other range.
    private static string SchannelAlertBelowTls12(TlsHandshakeFailureOrigin origin, TlsVersion minimumVersion, TlsVersion maximumVersion) =>
        origin == TlsHandshakeFailureOrigin.AlertSent ? SchannelHandshakeNotReceived
        : minimumVersion == TlsVersion.Tls10 && maximumVersion == TlsVersion.Tls11 ? SchannelFatalAlertReceived
        : SchannelUnsupportedFunction;

    /// <summary>
    /// The message for exit 101 when the server did not accept the hand-built client's ECH
    /// offer: the OpenSSL build's <c>ECH required:</c> and OpenSSL's error string for
    /// <c>SSL_R_ECH_REQUIRED</c>, on every platform (measured 2026-10-02 with curl 8.21.0 and
    /// OpenSSL 4.0.0, ADR-0359).
    /// </summary>
    public const string EchRequired = "ECH required: error:0A0001A8:SSL routines::ech required";

    /// <summary>
    /// The <c>-v</c> line written before exit 101 when the server that refused the ECH offer sent
    /// no <c>retry_configs</c> (curl 8.21.0's <c>ossl_trace_ech_retry_configs</c>, measured).
    /// </summary>
    public const string EchNoRetryConfigsLine = "ECH: no retry_configs (rv = 1)";

    /// <summary>
    /// The OpenSSL build's message for exit 35 when the hand-built client's handshake fails
    /// for a reason other than verification: the server closing is OpenSSL's unexpected-EOF
    /// error string, a <c>protocol_version</c> alert the client sent is OpenSSL's
    /// <c>unsupported protocol</c>, a record naming a major version other than 3 (an HTTP reply on a TLS port) is
    /// <c>wrong version number</c>, an <c>unexpected_message</c> or <c>decode_error</c> alert the client sent is the local
    /// reason OpenSSL gave for it (<c>unexpected message</c>, <c>length mismatch</c>), as is one for a message or certificate of the wrong
    /// length (<c>excessive message size</c>, <c>cert length mismatch</c>), a server's signature that does not verify is the
    /// first error of <see cref="OpenSslSignatureFailure" />, and any other alert is OpenSSL's
    /// error string for it, reason code 1000 plus the alert, named as OpenSSL 3 names it, or <c>reason(N)</c> as OpenSSL
    /// prints a reason it has no string for. A server's <c>certificate_expired</c> and <c>certificate_required</c> alerts
    /// have the lines <see cref="OpenSslSslConnectError" /> gives them.
    /// </summary>
    /// <param name="failure">Why the hand-built handshake failed.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslHandBuiltHandshakeFailure(TlsHandshakeFailure failure)
    {
        if (failure.RefusedSignature is { } signature)
        {
            return OpenSslSignatureFailure.MessageOf(signature);
        }

        if (OpenSslLocalFailureError(failure) is { } localError)
        {
            return $"TLS connect error: {localError}";
        }

        var reason = 1000 + (int)failure.Alert;
        var text = OpenSslAlertReasons.GetValueOrDefault(failure.Alert, $"reason({reason})");
        var error = $"error:{0x0A000000 | reason:X8}:SSL routines::{text}";
        return failure.Origin == TlsHandshakeFailureOrigin.AlertReceived ? OpenSslHandshakeErrorLine(error) : $"TLS connect error: {error}";
    }

    /// <summary>
    /// The OpenSSL build's exit 60 message for a server's <c>certificate_expired</c> alert: curl 8.24.0 (OpenSSL 3.5.10)
    /// reads that alert as a failed verification, where every other certificate alert but
    /// <c>certificate_required</c> is exit 35 (measured, BL-6971).
    /// </summary>
    internal const string OpenSslCertificateVerificationFailed = "SSL certificate verification failed";

    /// <summary>
    /// The exit code of the OpenSSL build's failed hand-built handshake: <see cref="CurlExitCode.PeerFailedVerification" />
    /// for a server's <c>certificate_expired</c> alert, <see cref="CurlExitCode.SslClientCert" /> for its
    /// <c>certificate_required</c> alert, <see cref="CurlExitCode.SslConnectError" /> for every other failure.
    /// </summary>
    /// <param name="failure">Why the hand-built handshake failed.</param>
    /// <returns>The exit code that goes with <see cref="OpenSslHandBuiltHandshakeFailure" />'s message.</returns>
    public static CurlExitCode OpenSslHandBuiltHandshakeExitCode(TlsHandshakeFailure failure) =>
        OpenSslExitCodeOf(OpenSslHandBuiltHandshakeFailure(failure));

    // The reason codes of the two received alerts curl's OpenSSL build reads apart, 1000 plus alerts 45 and 116. The code is
    // matched, not the wording: OpenSSL 3.0 says "sslv3 alert certificate expired" where 3.5 says "ssl/tls alert ...".
    private const string OpenSslCertificateExpiredAlertCode = "error:0A000415:";

    private const string OpenSslCertificateRequiredAlertCode = "error:0A00045C:";

    private const string OpenSslClientCertificateProblemPrefix = "TLS cert problem: ";

    // The line curl 8.24.0 prints for the error OpenSSL queued during the handshake (STD-526, BL-6997, measured).
    private static string OpenSslHandshakeErrorLine(string openSslError) =>
        openSslError.StartsWith(OpenSslCertificateExpiredAlertCode, StringComparison.Ordinal) ? OpenSslCertificateVerificationFailed
        : openSslError.StartsWith(OpenSslCertificateRequiredAlertCode, StringComparison.Ordinal) ? $"{OpenSslClientCertificateProblemPrefix}{openSslError}"
        : $"TLS connect error: {openSslError}";

    private static CurlExitCode OpenSslExitCodeOf(string message) =>
        message == OpenSslCertificateVerificationFailed ? CurlExitCode.PeerFailedVerification
        : message.StartsWith(OpenSslClientCertificateProblemPrefix, StringComparison.Ordinal) ? CurlExitCode.SslClientCert
        : CurlExitCode.SslConnectError;

    // The error OpenSSL queues for a failure it found itself, as opposed to the text of an alert the server sent
    // (measured with curl 8.24.0 on OpenSSL 3.5.10, STD-434, BL-6911): an HTTP reply to the ClientHello is a wrong version
    // number, a record the client cannot accept is an unexpected message, and a ServerHello it cannot decode is a length mismatch.
    private static string? OpenSslLocalFailureError(TlsHandshakeFailure failure)
    {
        if (failure.Origin == TlsHandshakeFailureOrigin.TransportClosed)
        {
            return OpenSslUnexpectedEof;
        }

        if (failure.ReceivedRecordOfAnotherMajorVersion)
        {
            return OpenSslWrongVersionNumber;
        }

        if (failure.UndecodableOcspResponse is { } response)
        {
            return OpenSslUndecodableOcspResponse(response);
        }

        return OpenSslRefusedMessageError(failure) ?? OpenSslUnusableKeyError(failure) ?? OpenSslErrorOfAlert(failure);
    }

    // The error for an extension in a message it does not belong in, for a certificate followed by other bytes, for a message wrong
    // inside, or for one refused by the length its header names (measured with curl 8.24.0 on OpenSSL 4.1.1, BL-7282, BL-7327, BL-7346),
    // or for a record that does not decrypt (BL-7360).
    private static string? OpenSslRefusedMessageError(TlsHandshakeFailure failure)
    {
        if (failure.ExtensionMisplaced)
        {
            return OpenSslBadExtension;
        }

        if (failure.CertificateLengthMismatched)
        {
            return OpenSslCertificateLengthMismatch;
        }

        return OpenSslMessageContentError(failure);
    }

    // The error for a message wrong inside, or refused by the length its header names.
    private static string? OpenSslMessageContentError(TlsHandshakeFailure failure)
    {
        if (failure.ReadFault is { } fault)
        {
            return OpenSslReadFaults[fault];
        }

        return failure is { MessageRefusedByHeader: true, Alert: TlsAlertDescription.IllegalParameter } ? OpenSslExcessiveMessageSize : null;
    }

    // What OpenSSL 3.5.10 queues for a handshake message that is wrong inside (ADR-1967), a record that does not decrypt (ADR-1982) or an alert or empty record it does not take (ADR-1997),
    // measured with curl 8.24.0.
    private static readonly FrozenDictionary<TlsReadFault, string> OpenSslReadFaults = new Dictionary<TlsReadFault, string>
    {
        [TlsReadFault.InvalidAlert] = "error:0A0000CD:SSL routines::invalid alert",
        [TlsReadFault.UnknownAlertType] = "error:0A0000F6:SSL routines::unknown alert type",
        [TlsReadFault.TooManyWarningAlerts] = "error:0A000199:SSL routines::too many warn alerts",
        [TlsReadFault.NoRenegotiation] = "error:0A000153:SSL routines::no renegotiation",
        [TlsReadFault.RecordTooSmall] = "error:0A00012A:SSL routines::record too small",
        [TlsReadFault.BadLength] = "error:0A00010F:SSL routines::bad length",
        [TlsReadFault.BadExtension] = OpenSslBadExtension,
        [TlsReadFault.BadPacket] = OpenSslBadPacket,
        [TlsReadFault.CipherOperationFailed] = "error:1C800066:Provider routines::cipher operation failed",
        [TlsReadFault.LengthMismatch] = OpenSslLengthMismatch,
        [TlsReadFault.LengthTooShort] = "error:0A0000A0:SSL routines::length too short",
        [TlsReadFault.UnsafeLegacyRenegotiation] = "error:0A000152:SSL routines::unsafe legacy renegotiation disabled",
        [TlsReadFault.BadDigestLength] = "error:0A00006F:SSL routines::bad digest length",
        [TlsReadFault.DigestCheckFailed] = "error:0A000095:SSL routines::digest check failed",
        [TlsReadFault.MissingSignatureAlgorithms] = "error:0A000070:SSL routines::missing sigalgs extension",
        [TlsReadFault.SignatureAlgorithmsError] = "error:0A000168:SSL routines::signature algorithms error",
        [TlsReadFault.UnsupportedStatusType] = "error:0A000149:SSL routines::unsupported status type",
        [TlsReadFault.WrongCurve] = "error:0A00017A:SSL routines::wrong curve",
        [TlsReadFault.WrongSignatureType] = "error:0A000172:SSL routines::wrong signature type",
    }.ToFrozenDictionary();

    private const string OpenSslUndecryptableRecord = "error:0A000119:SSL routines::decryption failed or bad record mac";

    private const string OpenSslExcessiveMessageSize = "error:0A000098:SSL routines::excessive message size";

    private const string OpenSslCertificateLengthMismatch = "error:0A000087:SSL routines::cert length mismatch";

    // The error for a key the handshake could not go on with: the client certificate's issuer's, its own, or the server's DHE one.
    private static string? OpenSslUnusableKeyError(TlsHandshakeFailure failure)
    {
        if (failure.ClientCertificateChainRefused)
        {
            return OpenSslIssuerKeyTooSmall;
        }

        if (failure.ClientKeyRequiresLongerSalt)
        {
            return OpenSslPssSaltTooSmall;
        }

        return failure.DhePrimeTooSmall ? OpenSslDhKeyTooSmall : null;
    }

    // The error OpenSSL queues for the alert itself: its own for one the client sent, and none at all for a
    // close_notify the server sent in the middle of the handshake (STD-497). Any other received alert is null here.
    private static string? OpenSslErrorOfAlert(TlsHandshakeFailure failure) => failure.Origin switch
    {
        TlsHandshakeFailureOrigin.AlertSent => OpenSslErrorsOfAlertsSent.GetValueOrDefault(failure.Alert),
        _ => failure.Alert == TlsAlertDescription.CloseNotify ? OpenSslEmptyErrorQueue : null,
    };

    // The error OpenSSL queues when the client sends the alert, not the text of the alert as a server sends it.
    private static readonly FrozenDictionary<TlsAlertDescription, string> OpenSslErrorsOfAlertsSent = new Dictionary<TlsAlertDescription, string>
    {
        [TlsAlertDescription.ProtocolVersion] = OpenSslUnsupportedProtocol,
        [TlsAlertDescription.UnexpectedMessage] = OpenSslUnexpectedMessage,
        [TlsAlertDescription.BadRecordMac] = OpenSslUndecryptableRecord,
        [TlsAlertDescription.RecordOverflow] = OpenSslDataLengthTooLong,
        [TlsAlertDescription.DecodeError] = OpenSslLengthMismatch,
        [TlsAlertDescription.UnsupportedExtension] = OpenSslUnsolicitedExtension,
    }.ToFrozenDictionary();

    // An extension the server sent unasked, a staple included, measured with curl 8.24.0 (ADR-1895).
    private const string OpenSslUnsolicitedExtension = "error:0A0000D9:SSL routines::unsolicited extension";

    private const string OpenSslBadExtension = "error:0A00006E:SSL routines::bad extension";

    private const string OpenSslBadPacket = "error:0A0000F0:SSL routines::bad packet";

    // A staple OpenSSL cannot decode: what is wrong with its lengths, else that it is no OCSPResponse (measured with curl 8.24.0, ADR-1895).
    private static string OpenSslUndecodableOcspResponse(byte[] response) =>
        response.Length == 0 ? OpenSslBadPacket : DerFramingError.Of(response, out _) ?? OpenSslWrongTag;

    private const string OpenSslLengthMismatch = "error:0A00009F:SSL routines::length mismatch";

    /// <summary>
    /// The Schannel build's message for exit 60: the server certificate or its host name
    /// did not verify.
    /// </summary>
    /// <param name="errors">What the verification found wrong.</param>
    /// <param name="chain">The chain built for the server certificate, if one was presented.</param>
    /// <param name="targetHost">The host the certificate was checked against, IPv6 without brackets.</param>
    /// <param name="hasCaCertificateFile">
    /// <see langword="true" /> when <c>--cacert</c> replaced the system store.
    /// </param>
    /// <returns>The message curl prints.</returns>
    /// <remarks>
    /// A chain failure is reported before a name mismatch. With <c>--cacert</c> it names the
    /// first of a certificate out of its validity period, an incomplete chain, an untrusted
    /// root and an unknown revocation status; without it, every chain failure that reaches
    /// exit 60 is an untrusted root (see <see cref="IsSchannelCertificateExpired" /> for the
    /// one that does not). Without <c>--cacert</c> a name mismatch is Schannel's
    /// <c>SEC_E_WRONG_PRINCIPAL</c>; with it, curl's own check names the host, or for an IP
    /// literal whether the certificate has a subjectAltName extension.
    /// </remarks>
    public static string SchannelPeerFailedVerification(
        SslPolicyErrors errors,
        X509Chain? chain,
        string targetHost,
        bool hasCaCertificateFile)
    {
        if (errors != SslPolicyErrors.RemoteCertificateNameMismatch)
        {
            return hasCaCertificateFile ? SchannelCaCertificateFileChainError(chain) : SchannelUntrustedRoot;
        }

        if (!hasCaCertificateFile)
        {
            return SchannelWrongPrincipal;
        }

        if (ToIpAddressFamily(targetHost) is null)
        {
            return $"schannel: CertGetNameString() failed to match connection hostname ({targetHost}) against server certificate names";
        }

        return FindAlternativeNames(chain!.ChainElements[0].Certificate) is null
            ? SchannelIpAddressWithoutAlternativeNames
            : SchannelIpAddressNotAmongAlternativeNames;
    }

    /// <summary>
    /// The Schannel build's message for exit 35 when the system store's check finds the
    /// server certificate out of its validity period, measured against
    /// <c>https://expired.badssl.com/</c>: Schannel fails the handshake itself with
    /// <c>SEC_E_CERT_EXPIRED</c>, which it also returns for a certificate not yet valid.
    /// </summary>
    public const string SchannelCertificateExpired =
        "schannel: next InitializeSecurityContext failed: SEC_E_CERT_EXPIRED (0x80090328) - The received certificate has expired.";

    /// <summary>
    /// Whether the Schannel build, checking against the system store, fails the handshake
    /// with <see cref="SchannelCertificateExpired" /> (exit 35) rather than exit 60: the
    /// chain is trusted and the host name matches, but a certificate in it is out of its
    /// validity period.
    /// </summary>
    /// <param name="errors">What the verification found wrong.</param>
    /// <param name="chain">The chain built for the server certificate, if one was presented.</param>
    /// <returns><see langword="true" /> when being out of date is the only thing wrong.</returns>
    public static bool IsSchannelCertificateExpired(SslPolicyErrors errors, X509Chain? chain) =>
        errors == SslPolicyErrors.RemoteCertificateChainErrors && ChainStatus(chain) == X509ChainStatusFlags.NotTimeValid;

    /// <summary>
    /// The OpenSSL build's message for exit 60: the host name did not match, or it did and
    /// the chain did not verify, reported as OpenSSL's verify result.
    /// </summary>
    /// <param name="errors">What the verification found wrong.</param>
    /// <param name="chain">The chain built for the server certificate, if one was presented.</param>
    /// <param name="targetHost">The host the certificate was checked against, IPv6 without brackets.</param>
    /// <returns>The message curl prints.</returns>
    /// <remarks>
    /// curl checks the name first, so a name mismatch is reported even when the chain also
    /// failed (BL-150, measured). Since curl 8.24.0 a certificate is matched against its DNS
    /// or IP subjectAltName entries alone, never its common name, and the message names the
    /// kind of target (BL-6745).
    /// </remarks>
    public static string OpenSslPeerFailedVerification(SslPolicyErrors errors, X509Chain? chain, string targetHost)
    {
        // A chain whose build ended with error 1 holds no certificate to name a mismatch from.
        if (!errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch) || CertificateChainBuild.EndedAsUnspecified(chain))
        {
            return $"SSL certificate OpenSSL verify result: {OpenSslVerifyError(chain)}";
        }

        var shownHost = IsBracketedByCurl(targetHost) ? $"[{targetHost}]" : targetHost;
        return $"SSL: no alternative certificate subject name matches target {DescribeTarget(targetHost)} '{shownHost}'";
    }

    /// <summary>
    /// Names the host as the URL spelled it in an OpenSSL host name mismatch message
    /// (<c>... target hostname 'x'</c>), where the handshake checked the certificate against its
    /// <c>xn--</c> form: curl's OpenSSL build prints the name as typed, so
    /// <c>https://café.test/</c> fails with <c>'café.test'</c> (measured with curl 8.18.0, OpenSSL
    /// 3.5.5, STD-346). Any other message is returned as it is.
    /// </summary>
    /// <param name="message">The failure message the handshake gave.</param>
    /// <param name="verifiedHost">The host the certificate was checked against.</param>
    /// <param name="typedHost">The host as the URL spelled it.</param>
    /// <returns>The message naming <paramref name="typedHost" />.</returns>
    public static string OpenSslMismatchNamingTypedHost(string message, string verifiedHost, string typedHost) =>
        message.Replace($"target hostname '{verifiedHost}'", $"target hostname '{typedHost}'", StringComparison.Ordinal);

    /// <summary>
    /// The Schannel build's message for exit 35: the handshake failed for a reason other
    /// than verification, named by the security status Schannel returned, or by the socket
    /// error when the connection failed under it.
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelSslConnectError(Exception exception) =>
        SchannelSslConnectError(exception, offersOnlyVersionsBelowTls12: false);

    /// <summary>
    /// The Schannel build's message for exit 35, as <see cref="SchannelSslConnectError(Exception)" />
    /// gives it, except that when the handshake offered only TLS 1.0 or TLS 1.1, a security
    /// status is not named: the message is <c>failed to receive handshake</c>, as curl's
    /// Schannel build reported every such range measured against a TLS 1.2 server
    /// (<c>--tls-max 1.1</c>, <c>--tls-max 1.0</c>, <c>--tlsv1.0 --tls-max 1.1</c>,
    /// <c>--tlsv1.1 --tls-max 1.1</c>, <c>--tlsv1.0 --tls-max 1.0</c>; curl 8.21.0, 2026-09-28,
    /// BL-502), where <see cref="System.Net.Security.SslStream" /> returns
    /// <c>SEC_E_UNSUPPORTED_FUNCTION</c> for a range Windows 11 will not offer and
    /// <c>SEC_E_ILLEGAL_MESSAGE</c> for the server's refusal of one it will.
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <param name="offersOnlyVersionsBelowTls12">
    /// <see langword="true" /> when the ceiling was TLS 1.0 or TLS 1.1.
    /// </param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelSslConnectError(Exception exception, bool offersOnlyVersionsBelowTls12)
    {
        if (SocketFailure(exception, SchannelSocketErrorTexts) is { } socketFailure)
        {
            return socketFailure;
        }

        if (exception is ServerSslv2RecordException)
        {
            return SchannelInvalidToken;
        }

        if (IsMalformedFrame(exception))
        {
            return exception is ServerRecordVersionAboveTlsException ? SchannelInvalidParameter : SchannelInvalidToken;
        }

        return offersOnlyVersionsBelowTls12 ? SchannelHandshakeNotReceived : SchannelStatusOrAlertFailure(exception);
    }

    // The status SslStream's Win32Exception carries, or the alert its message names when the status is none or
    // SEC_E_ILLEGAL_MESSAGE, which Schannel returns for most alerts (STD-444).
    private static string SchannelStatusOrAlertFailure(Exception exception)
    {
        var securityStatus = FindInnerException<Win32Exception>(exception);
        if (securityStatus is null)
        {
            return NamedAlertLine(exception) ?? InternalExceptionStatusLine(exception) ?? SchannelHandshakeNotReceived;
        }

        return securityStatus.NativeErrorCode == SecEIllegalMessage
            ? NamedAlertLine(exception) ?? SchannelFatalAlertReceived
            : SchannelSecurityStatusFailure(securityStatus);
    }

    // SslStream names the alert it received in its AuthenticationException ("... sent a TLS alert: 'CertificateRevoked'.");
    // Schannel's curl prints the status it returned for that alert, as the hand-built client does (STD-444).
    private static string? NamedAlertLine(Exception exception)
    {
        var message = FindInnerException<AuthenticationException>(exception)?.Message;
        var start = message?.IndexOf(ReceivedAlertNamePrefix, StringComparison.Ordinal) ?? -1;
        if (start < 0)
        {
            return null;
        }

        var name = message![(start + ReceivedAlertNamePrefix.Length)..];
        name = name[..Math.Max(name.IndexOf('\'', StringComparison.Ordinal), 0)];
        return Enum.TryParse<TlsAlertDescription>(name, out var alert) ? SchannelReceivedAlertStatuses.FatalAlertLine(alert) : null;
    }

    private const string ReceivedAlertNamePrefix = "TLS alert: '";

    // SslStream hands a status it has no name for over as an internal exception that holds only the status, a signed decimal, as
    // the last word of its message: no Win32Exception, no alert name and no HResult of its own. Schannel returns CRYPT_E_REVOKED
    // for a server's certificate_revoked alert on some handshakes (STD-444, measured with a server that sent the alert after the
    // ClientHello), and SEC_E_INVALID_PARAMETER for an empty TLS 1.3 CertificateRequest (BL-7414).
    private static readonly (string LastWord, string? Line)[] InternalExceptionStatusLines =
    [
        (" -2146885616", SchannelReceivedAlertStatuses.FatalAlertLine(TlsAlertDescription.CertificateRevoked)),
        (" -2146892963", SchannelInvalidParameter),
    ];

    private static string? InternalExceptionStatusLine(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            var named = Array.Find(InternalExceptionStatusLines, status => message.EndsWith(status.LastWord, StringComparison.Ordinal));
            if (named.Line is not null)
            {
                return named.Line;
            }
        }

        return null;
    }

    // curl's schannel_error: UNTRUSTED_ROOT and WRONG_PRINCIPAL each have a line of their own
    // (both exit 60, STD-282); ILLEGAL_MESSAGE never gets here, SchannelStatusOrAlertFailure words it; every other status
    // is the InitializeSecurityContext line.
    private static string SchannelSecurityStatusFailure(Win32Exception securityStatus)
    {
        var code = securityStatus.NativeErrorCode;
        var name = SecurityStatusNames.GetValueOrDefault(code, "Unknown error");
        return code switch
        {
            SecEUntrustedRoot => SchannelUntrustedRoot,
            SecEWrongPrincipal => $"schannel: SNI or certificate check failed: {name} (0x{code:x8}) - {securityStatus.Message}",
            _ => $"schannel: next InitializeSecurityContext failed: {name} (0x{code:x8}) - {securityStatus.Message}",
        };
    }

    /// <summary>
    /// The Schannel build's message for exit 35 from <see cref="System.Net.Security.SslStream" />'s
    /// failure and the <c>--tls-max</c> ceiling: as <see cref="SchannelSslConnectError(Exception, bool)" />
    /// gives it, except that with a TLS 1.2 ceiling a server refusing the version with a
    /// <c>protocol_version</c> alert is <c>SEC_E_UNSUPPORTED_FUNCTION</c>, as curl 8.22.0's
    /// Schannel build reported <c>--tls-max 1.2</c> against a TLS 1.3-only server (BL-3235's
    /// <c>tls-max-1.2-vs-1.3</c> case, ADR-0796), where <see cref="System.Net.Security.SslStream" />
    /// returns <c>SEC_E_ILLEGAL_MESSAGE</c>.
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <param name="maximumVersion">The highest version offered, <c>--tls-max</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelSslConnectError(Exception exception, TlsVersion maximumVersion) =>
        IsRecordVersionAboveTlsSchannelCallsIllegal(exception, maximumVersion) ? SchannelFatalAlertReceived
        : maximumVersion is not (TlsVersion.Tls10 or TlsVersion.Tls11) && IsProtocolVersionRefusal(exception)
            ? SchannelUnsupportedFunction
            : SchannelSslConnectError(exception, maximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11);

    // A first record with a major version above 3 is SEC_E_INVALID_PARAMETER only when it is a handshake record
    // and the ceiling is not TLS 1.2; an alert record, or any record under that ceiling, is SEC_E_ILLEGAL_MESSAGE (STD-407).
    private static bool IsRecordVersionAboveTlsSchannelCallsIllegal(Exception exception, TlsVersion maximumVersion) =>
        exception is ServerRecordVersionAboveTlsException above && (above.IsAlertRecord || maximumVersion == TlsVersion.Tls12);

    /// <summary>
    /// The exit code of a failed Schannel-build handshake, as curl 8.23.0's <c>schannel_error</c>
    /// maps the status: SEC_E_UNTRUSTED_ROOT and SEC_E_WRONG_PRINCIPAL are
    /// <see cref="CurlExitCode.PeerFailedVerification" />, even under <c>-k</c>; every other
    /// status is <see cref="CurlExitCode.SslConnectError" /> (STD-282, BL-6386).
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <param name="maximumVersion">The highest version offered, <c>--tls-max</c>.</param>
    /// <returns>The exit code that goes with <see cref="SchannelSslConnectError(Exception, TlsVersion)" />'s message.</returns>
    public static CurlExitCode SchannelSslConnectExitCode(Exception exception, TlsVersion maximumVersion)
    {
        var message = SchannelSslConnectError(exception, maximumVersion);
        return message == SchannelUntrustedRoot || message.StartsWith("schannel: SNI or certificate check failed", StringComparison.Ordinal)
            ? CurlExitCode.PeerFailedVerification
            : CurlExitCode.SslConnectError;
    }

    // SslStream's exception for a protocol_version alert: SEC_E_ILLEGAL_MESSAGE under an
    // AuthenticationException naming the alert.
    private static bool IsProtocolVersionRefusal(Exception exception) =>
        FindInnerException<Win32Exception>(exception)?.NativeErrorCode == SecEIllegalMessage
        && FindInnerException<AuthenticationException>(exception)?.Message.Contains(ProtocolVersionAlertNamed, StringComparison.Ordinal) == true;

    /// <summary>
    /// The OpenSSL build's message for exit 35: the handshake failed for a reason other
    /// than verification, named by OpenSSL's error string.
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <returns>
    /// The message curl prints. A socket error, such as the server resetting the connection,
    /// is curl's <c>Recv failure</c> line. Otherwise, when no OpenSSL error string is in the
    /// exception, a bare <see cref="IOException" /> innermost, which is how
    /// <see cref="SslStream" /> reports the server closing mid-handshake, is OpenSSL's
    /// unexpected-EOF error string; any other innermost exception's message stands in for one.
    /// The error string of a received <c>certificate_expired</c> alert is <c>SSL certificate verification failed</c>
    /// instead, and that of a <c>certificate_required</c> alert follows <c>TLS cert problem: </c> (STD-526).
    /// </returns>
    public static string OpenSslSslConnectError(Exception exception)
    {
        if (SocketFailure(exception, OpenSslSocketErrorTexts) is { } socketFailure)
        {
            return socketFailure;
        }

        if (OpenSslMalformedRecordError(exception) is { } malformedRecord)
        {
            return $"TLS connect error: {malformedRecord}";
        }

        var innermost = exception;
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (OpenSslNamedError(current) is { } named)
            {
                return OpenSslHandshakeErrorLine(named);
            }

            innermost = current;
        }

        return innermost.GetType() == typeof(IOException)
            ? $"TLS connect error: {OpenSslUnexpectedEof}"
            : $"TLS connect error: {innermost.Message}";
    }

    /// <summary>
    /// The exit code of a failed OpenSSL-build handshake <see cref="SslStream" /> ran, as
    /// <see cref="OpenSslHandBuiltHandshakeExitCode" /> gives it for the hand-built client.
    /// </summary>
    /// <param name="exception">What the handshake threw.</param>
    /// <returns>The exit code that goes with <see cref="OpenSslSslConnectError" />'s message.</returns>
    public static CurlExitCode OpenSslSslConnectExitCode(Exception exception) => OpenSslExitCodeOf(OpenSslSslConnectError(exception));

    // The first record the server sent was no record the handshake can use: an SSLv2-format header, one declaring more than a
    // record may hold, or any other bytes SslStream names a malformed frame (STD-497, BL-1950).
    private static string? OpenSslMalformedRecordError(Exception exception) =>
        exception is ServerSslv2RecordException ? OpenSslUnexpectedMessage
        : exception is ServerRecordTooLongException ? OpenSslDataLengthTooLong
        : IsMalformedFrame(exception) ? OpenSslWrongVersionNumber
        : null;

    // The error string an exception of the handshake's chain carries, as curl prints it. .NET's OpenSSL words an oversized
    // record "packet length too long", where curl's says "data length too long"; the server's close_notify is an empty error queue,
    // and so is a proxy that closed the HTTP/2 tunnel under the handshake (STD-523, measured with curl 8.24.0).
    private static string? OpenSslNamedError(Exception exception) =>
        exception.Message.StartsWith(OpenSslPacketLengthTooLongCode, StringComparison.Ordinal) ? OpenSslDataLengthTooLong
        : exception.Message.StartsWith(OpenSslErrorStringPrefix, StringComparison.Ordinal) ? InCurlsAlertWords(exception.Message)
        : exception is HttpProxyTunnelEndedException || exception.Message.Contains(OpenSslZeroReturnNamed, StringComparison.Ordinal) ? OpenSslEmptyErrorQueue
        : null;

    /// <summary>
    /// The Schannel build's message for exit 77: the <c>--cacert</c> file could not be
    /// opened.
    /// </summary>
    /// <param name="caCertificateFile">The path given to <c>--cacert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelCaCertificateFileUnusable(string caCertificateFile) =>
        $"schannel: failed to open CA file '{caCertificateFile}'";

    /// <summary>
    /// The Schannel build's message for exit 77: a <c>BEGIN CERTIFICATE</c> line in the
    /// <c>--cacert</c> file has no <c>END CERTIFICATE</c> line after it (measured with curl
    /// 8.22.0 Schannel, BL-5884).
    /// </summary>
    /// <param name="caCertificateFile">The path given to <c>--cacert</c>, or <c>(memory blob)</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelCaCertificateFileNotFormatted(string caCertificateFile) =>
        $"schannel: CA file '{caCertificateFile}' is not correctly formatted";

    /// <summary>
    /// The Schannel build's message for exit 77: a <c>CERTIFICATE</c> block in the
    /// <c>--cacert</c> file yields no certificate (measured with curl 8.22.0 Schannel, BL-5884).
    /// </summary>
    /// <param name="caCertificateFile">The path given to <c>--cacert</c>, or <c>(memory blob)</c>.</param>
    /// <param name="bodyIsEmpty">Whether the block's body is empty or only whitespace.</param>
    /// <returns>The message curl prints: Windows' text for the error the block's body raised.</returns>
    public static string SchannelCaCertificateNotExtracted(string caCertificateFile, bool bodyIsEmpty) =>
        $"schannel: failed to extract certificate from CA file '{caCertificateFile}': "
        + (bodyIsEmpty ? "An error occurred during encode or decode operation." : "Cannot find the requested object.");

    /// <summary>
    /// The OpenSSL build's message for exit 77: the <c>--cacert</c> file could not be
    /// read, or holds no certificate, or holds one that does not parse.
    /// </summary>
    /// <param name="caCertificateFile">The path given to <c>--cacert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslCaCertificateFileUnusable(string caCertificateFile) =>
        $"error adding trust anchors from file: {caCertificateFile}";

    /// <summary>
    /// The reason curl's Windows build gives under <c>-v</c> when a QUIC connect cannot use the <c>--cacert</c> file, exit 77 (measured
    /// with curl 8.24.0 on LibreSSL, ADR-1796).
    /// </summary>
    /// <param name="caCertificateFile">The path given to <c>--cacert</c>.</param>
    /// <param name="caCertificateDirectory">The path given to <c>--capath</c>, or <see langword="null" />.</param>
    /// <returns>The message curl prints.</returns>
    public static string LibreSslCaCertificateFileUnusable(string caCertificateFile, string? caCertificateDirectory) =>
        $"error adding trust anchors from locations:  CAfile: {caCertificateFile} CApath: {caCertificateDirectory ?? "none"}";

    /// <summary>
    /// The OpenSSL build's message for exit 82: the <c>--crlfile</c> could not be read, or
    /// holds no PEM certificate revocation list, or one that does not decode (measured with
    /// curl 8.18.0's OpenSSL build for garbage, an empty file, a DER list and a directory, BL-609).
    /// </summary>
    /// <param name="revocationListFile">The path given to <c>--crlfile</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslRevocationListFileUnusable(string revocationListFile) =>
        $"error loading CRL file: {revocationListFile}";

    /// <summary>
    /// The OpenSSL build's message for exit 60 when a <c>--crlfile</c> check refuses the chain,
    /// e.g. <c>SSL certificate OpenSSL verify result: certificate revoked (23)</c> (BL-609).
    /// </summary>
    /// <param name="verifyResult">The refusal's <see cref="OpenSslVerifyResult" /> code.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslRevocationListRefusal(long verifyResult) =>
        $"SSL certificate OpenSSL verify result: {OpenSslRevocationListErrorTexts[verifyResult]} ({verifyResult})";

    /// <summary>
    /// OpenSSL's text for a chain with a key or signature below the security level, e.g.
    /// <c>EE certificate key too weak</c> (STD-519, BL-6975).
    /// </summary>
    /// <param name="verifyResult">The refusal's <see cref="OpenSslVerifyResult" /> code, 66, 67 or 68.</param>
    /// <returns>The text, without the code.</returns>
    internal static string OpenSslSecurityLevelError(long verifyResult) => OpenSslSecurityLevelErrorTexts[verifyResult];

    /// <summary>
    /// The Schannel build's message for exit 58 when the <c>--cert</c> file cannot be opened:
    /// it is missing, or is a directory.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelClientCertificateNotFound(string clientCertificateFile) =>
        $"schannel: Failed to get certificate location or file for {clientCertificateFile}";

    /// <summary>
    /// The Schannel build's message for exit 58 when the store a <c>--cert</c> store path
    /// names does not open, measured 2026-09-27 for <c>CurrentUser\NOSUCHSTORE\…</c>.
    /// </summary>
    /// <param name="storeLocationFlag">The location's <c>CERT_SYSTEM_STORE_*</c> flag, printed in lowercase hex.</param>
    /// <param name="storeName">The store name as written.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelCertificateStoreNotOpened(int storeLocationFlag, string storeName) =>
        $"schannel: Failed to open cert store {storeLocationFlag:x} {storeName}, last error is 0x00000002";

    /// <summary>
    /// The Schannel build's message for exit 58 when no certificate in the store has the
    /// <c>--cert</c> store path's thumbprint, measured 2026-09-27.
    /// </summary>
    public const string SchannelClientCertificateNotInStore = "schannel: client cert not found in cert store";

    /// <summary>
    /// Every build's message for exit 90, when the server's public key does not match
    /// <c>--pinnedpubkey</c>, the key file cannot be read or holds no key: measured with curl
    /// 8.21.0's Schannel build and curl 8.18.0's OpenSSL build, 2026-09-29 (BL-608).
    /// </summary>
    public const string PinnedPublicKeyMismatch = "SSL: public key does not match pinned public key";

    /// <summary>
    /// Every build's message for exit 35 when a <c>--curves</c> list the OpenSSL build accepts
    /// leaves no group to offer, such as <c>?bogus</c> or <c>-X25519</c>: measured with curl
    /// 8.18.0's OpenSSL 3.5.5 build, 2026-09-30 (BL-709, ADR-0284).
    /// </summary>
    public const string OpenSslNoSuitableGroups = "TLS connect error: error:0A000127:SSL routines::no suitable groups";

    /// <summary>
    /// Every build's message for exit 35 when a <c>--curves</c> list stars only groups
    /// TLS 1.3 cannot share a key for, such as <c>*brainpoolP256r1:P-384</c>, and TLS 1.3 is
    /// offered: measured with curl 8.18.0's OpenSSL 3.5.5 build, 2026-10-01 (BL-1082).
    /// </summary>
    public const string OpenSslNoSuitableKeyShare = "TLS connect error: error:0A000065:SSL routines::no suitable key share";

    /// <summary>
    /// Every build's message for exit 35 when a <c>--sigalgs</c> list names only schemes the
    /// client cannot offer, such as <c>RSA+SHA1</c>: measured with curl 8.18.0's OpenSSL 3.5.5
    /// build, 2026-09-30 (BL-709, ADR-0284).
    /// </summary>
    public const string OpenSslNoSuitableSignatureAlgorithm = "TLS connect error: error:0A000076:SSL routines::no suitable signature algorithm";

    /// <summary>
    /// Every build's message for exit 35 when a <c>--sigalgs</c> list names no scheme TLS 1.2
    /// can check, such as <c>RSA+SHA1</c> or <c>mldsa65</c>, under a TLS 1.2 ceiling: measured
    /// with curl 8.18.0's OpenSSL 3.5.5 build, 2026-10-01 (BL-1094).
    /// </summary>
    public const string OpenSslNoCiphersAvailable = "TLS connect error: error:0A0000B5:SSL routines::no ciphers available";

    /// <summary>
    /// The OpenSSL build's message for exit 35 when no TLS version is left to offer, as under
    /// <c>--tls-max 1.0</c> or <c>--tls-max 1.1</c>, which OpenSSL 3's security level forbids:
    /// measured with curl 8.18.0's OpenSSL 3.5.5 build, 2026-10-02 (BL-1152, ADR-0364).
    /// </summary>
    public const string OpenSslNoProtocolsAvailable = "TLS connect error: error:0A0000BF:SSL routines::no protocols available";

    /// <summary>
    /// Every build's message for exit 59 when OpenSSL refuses a <c>--curves</c> value, as curl
    /// 8.18.0's OpenSSL and LibreSSL builds print it (measured, ADR-0151, BL-709).
    /// </summary>
    /// <param name="curves">The value, verbatim.</param>
    /// <returns>The message curl prints.</returns>
    public static string CurvesListRefused(string curves) => $"failed setting curves list: '{curves}'";

    /// <summary>
    /// Every build's message for exit 59 when OpenSSL refuses a <c>--sigalgs</c> value, as curl
    /// 8.18.0's OpenSSL build prints it (measured, ADR-0151, BL-709).
    /// </summary>
    /// <param name="signatureAlgorithms">The value, verbatim.</param>
    /// <returns>The message curl prints.</returns>
    public static string SignatureAlgorithmsRefused(string signatureAlgorithms) => $"failed setting signature algorithms: '{signatureAlgorithms}'";

    /// <summary>
    /// curl's own text for exit 58, printed when the failure has no message of its own, as
    /// for a <c>--cert</c> store path whose thumbprint is not hex (measured 2026-09-27).
    /// </summary>
    public const string SslCertProblem = "Problem with the local SSL certificate";

    /// <summary>
    /// The Schannel build's message for exit 58 when the <c>--cert</c> file is empty.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelClientCertificateNotRead(string clientCertificateFile) =>
        $"schannel: Failed to read cert file {clientCertificateFile}";

    /// <summary>
    /// The Schannel build's message for exit 58 when the <c>--cert</c> file is not PKCS#12,
    /// such as a PEM or DER certificate: <c>CRYPT_E_BAD_ENCODE</c>.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelClientCertificateNotImported(string clientCertificateFile) =>
        $"schannel: Failed to import cert file {clientCertificateFile}, last error is 0x80092002";

    /// <summary>
    /// The Schannel build's message for exit 58 when the PKCS#12 <c>--cert</c> file does not
    /// open with the passphrase given, or with none.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelClientCertificatePasswordBad(string clientCertificateFile) =>
        $"schannel: Failed to import cert file {clientCertificateFile}, password is bad";

    /// <summary>
    /// curl 8.23.0's Schannel text for a PKCS#12 file that the passphrase opens and that gives no certificate with its private key, such as
    /// one whose encrypted key is broken (measured 2026-12-24, ADR-1933). The number is <c>CRYPT_E_NOT_FOUND</c>.
    /// </summary>
    /// <param name="clientCertificateFile">The <c>--cert</c> file.</param>
    /// <returns>The error text.</returns>
    public static string SchannelClientCertificateNotInFile(string clientCertificateFile) =>
        $"schannel: Failed to get certificate from file {clientCertificateFile}, last error is 0x80092004";

    /// <summary>OpenSSL's error string for a file that does not exist.</summary>
    public const string OpenSslNoSuchFile = "error:80000002:system library::No such file or directory";

    /// <summary>
    /// OpenSSL's error string for a file with no PEM block in it, which is also what a
    /// directory, an empty file and a DER or PKCS#12 file give.
    /// </summary>
    public const string OpenSslNoStartLine = "error:0480006C:PEM routines::no start line";

    /// <summary>
    /// The OpenSSL build's message for exit 58: the <c>--cert</c> file did not load as a PEM
    /// certificate.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <param name="openSslError">
    /// <see cref="OpenSslNoSuchFile" /> or <see cref="OpenSslNoStartLine" />.
    /// </param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslClientCertificateNotLoaded(string clientCertificateFile, string openSslError) =>
        $"could not load PEM client certificate from {clientCertificateFile}, OpenSSL error {openSslError}, (no key found, wrong passphrase, or wrong file format?)";

    /// <summary>
    /// The OpenSSL API builds' message for exit 58: the private key is of another type than the
    /// certificate's (measured with curl 8.24.0, ADR-1892).
    /// </summary>
    public const string OpenSslPrivateKeyOfAnotherType = "Private key does not match the certificate public key";

    /// <summary>
    /// The OpenSSL build's message for exit 43: the private key file is missing, holds no
    /// key, holds another key of the certificate's type, or is encrypted and the
    /// passphrase does not open it.
    /// </summary>
    /// <param name="privateKeyFile">The <c>--key</c> file, or the certificate file without one.</param>
    /// <param name="privateKeyType">The <c>--key-type</c> value as given, or <c>PEM</c> without one.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslPrivateKeyUnusable(string privateKeyFile, string privateKeyType) =>
        $"unable to set private key file: '{privateKeyFile}' type {privateKeyType}";

    /// <summary>
    /// The Schannel build's message for exit 58 when <c>--cert-type</c> names any type but
    /// <c>P12</c>.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string SchannelClientCertificateTypeIncompatible(string clientCertificateFile) =>
        $"schannel: certificate format compatibility error for {clientCertificateFile}";

    /// <summary>OpenSSL's error string for a path that is a directory.</summary>
    public const string OpenSslIsADirectory = "error:80000015:system library::Is a directory";

    /// <summary>OpenSSL's error string for a file it may not read.</summary>
    public const string OpenSslPermissionDenied = "error:8000000D:system library::Permission denied";

    /// <summary>OpenSSL's error string for an empty DER certificate file.</summary>
    public const string OpenSslAsn1Lib = "error:0A08000D:SSL routines::ASN1 lib";

    /// <summary>
    /// OpenSSL's error string for a DER file whose outer length runs past its end.
    /// </summary>
    public const string OpenSslNotEnoughData = "error:0680008E:asn1 encoding routines::not enough data";

    /// <summary>
    /// OpenSSL's error string for a DER file that is whole but is not a certificate.
    /// </summary>
    public const string OpenSslWrongTag = "error:068000A8:asn1 encoding routines::wrong tag";

    /// <summary>
    /// The OpenSSL build's message for exit 58: the <c>--cert</c> file did not load as a DER
    /// certificate (<c>--cert-type DER</c>).
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <param name="openSslError">The OpenSSL error string for why it did not load.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslDerClientCertificateNotLoaded(string clientCertificateFile, string openSslError) =>
        $"could not load ASN1 client certificate from {clientCertificateFile}, OpenSSL error {openSslError}, (no key found, wrong passphrase, or wrong file format?)";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when the <c>--cert-type P12</c> file cannot be
    /// opened.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslPkcs12NotOpened(string clientCertificateFile) =>
        $"could not open PKCS12 file '{clientCertificateFile}'";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when the <c>--cert-type P12</c> file is a
    /// directory, is empty or is not PKCS#12.
    /// </summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslPkcs12NotRead(string clientCertificateFile) =>
        $"error reading PKCS12 file '{clientCertificateFile}'";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when the passphrase, or its absence, does not
    /// open the <c>--cert-type P12</c> file.
    /// </summary>
    public const string OpenSslPkcs12PassphraseBad =
        "could not parse PKCS12 file, check password, OpenSSL error error:11800071:PKCS12 routines::mac verify failure";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when the passphrase opens the <c>--cert-type P12</c> file but its contents are
    /// encrypted by RC2 or another scheme of OpenSSL's legacy provider (BL-7305, measured with curl 8.24.0).
    /// </summary>
    public const string OpenSslPkcs12EncryptionUnsupported =
        "could not parse PKCS12 file, check password, OpenSSL error error:0308010C:digital envelope routines::unsupported";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when a <c>--cert-type P12</c> file without a MAC, or whose PBMAC1 the passphrase
    /// gives, holds something the passphrase does not decrypt (BL-7306, measured with curl 8.24.0).
    /// </summary>
    public const string OpenSslPkcs12NotDecrypted =
        "could not parse PKCS12 file, check password, OpenSSL error error:1C800064:Provider routines::bad decrypt";

    /// <summary>
    /// The message for exit 58 when a <c>--cert-type P12</c> file is decrypted but the system refuses to import its private key.
    /// curl's OpenSSL build imports no key into the system, so it has no such message (BL-7573).
    /// </summary>
    /// <param name="errorCode">The system's error code.</param>
    /// <returns>The message, naming the error.</returns>
    public static string Pkcs12PrivateKeyNotImported(int errorCode) =>
        $"could not load PKCS12 client certificate, system error 0x{errorCode:X8} importing the private key";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when a <c>--cert-type P12</c> file without a MAC is under a cipher without padding, which
    /// the wrong passphrase decrypts to no ASN.1 (BL-7315, measured with curl 8.24.0).
    /// </summary>
    public const string OpenSslPkcs12ContentsMalformed = $"could not parse PKCS12 file, check password, OpenSSL error {OpenSslWrongTag}";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when a PKCS#12 file's PBMAC1 names no key length, one outside 20 to 64 bytes or a
    /// salt that is not given (BL-7306, measured with curl 8.24.0).
    /// </summary>
    public const string OpenSslPkcs12NotParsed =
        "could not parse PKCS12 file, check password, OpenSSL error error:11800072:PKCS12 routines::parse error";

    /// <summary>The OpenSSL build's message for exit 58 when a PKCS#12 file's PBMAC1 derives its key by something other than PBKDF2 (BL-7306, measured with curl 8.24.0).</summary>
    public const string OpenSslPkcs12MacDerivationUnknown =
        "could not parse PKCS12 file, check password, OpenSSL error error:11880106:PKCS12 routines::passed invalid argument";

    /// <summary>The OpenSSL build's message for exit 58 when the parameters of a PKCS#12 file's PBMAC1 are malformed (BL-7306, measured with curl 8.24.0 and a field too many).</summary>
    public const string OpenSslPkcs12MacParametersMalformed =
        "could not parse PKCS12 file, check password, OpenSSL error error:06800094:asn1 encoding routines::sequence length mismatch";

    /// <summary>The OpenSSL build's message for exit 58 when a PKCS#12 file's PBMAC1 names no iteration (BL-7306, measured with curl 8.24.0).</summary>
    public const string OpenSslPkcs12MacIterationsInvalid =
        "could not parse PKCS12 file, check password, OpenSSL error error:1C80007B:Provider routines::invalid iteration count";

    /// <summary>The OpenSSL build's message for exit 58 when a PKCS#12 file's PBMAC1 names a negative iteration count (BL-7306, measured with curl 8.24.0).</summary>
    public const string OpenSslPkcs12MacIterationsNegative =
        "could not parse PKCS12 file, check password, OpenSSL error error:0780007D:common libcrypto routines::param unsigned integer negative value unsupported";

    /// <summary>OpenSSL's error string for a PEM block with no END line, or one that names another label.</summary>
    public const string OpenSslBadEndLine = "error:04800066:PEM routines::bad end line";

    /// <summary>OpenSSL's error string for a PEM certificate with a header, which a blank line after some of its base64 makes of it.</summary>
    public const string OpenSslNotProcType = "error:0480006B:PEM routines::not proc type";

    /// <summary>OpenSSL's error string for a PEM block whose contents are not base64.</summary>
    public const string OpenSslBadBase64Decode = "error:04800064:PEM routines::bad base64 decode";

    /// <summary>What OpenSSL's error string is when it queued no error, as for a PEM block with no contents.</summary>
    public const string OpenSslNoError = "error:00000000:lib(0)::reason(0)";

    /// <summary>OpenSSL's error string for DER whose tag and length octets are cut short.</summary>
    public const string OpenSslHeaderTooLong = "error:0680007B:asn1 encoding routines::header too long";

    /// <summary>OpenSSL's error string for a DER element longer than what holds it.</summary>
    public const string OpenSslTooLong = "error:0680009B:asn1 encoding routines::too long";

    /// <summary>OpenSSL's error string for an empty DER SEQUENCE.</summary>
    public const string OpenSslFieldMissing = "error:06800079:asn1 encoding routines::field missing";

    /// <summary>OpenSSL's error string for two zero octets where a DER element should start.</summary>
    public const string OpenSslUnexpectedEndOfContents = "error:0680009F:asn1 encoding routines::unexpected eoc";

    /// <summary>OpenSSL's error string for a <c>--cert</c> certificate whose own key is below the security level.</summary>
    public const string OpenSslClientKeyTooSmall = "error:0A00018F:SSL routines::ee key too small";

    /// <summary>OpenSSL's error string for a certificate sent after the client's own whose key is below the security level.</summary>
    public const string OpenSslIssuerKeyTooSmall = "error:0A00018D:SSL routines::ca key too small";

    /// <summary>OpenSSL's error string for a client key whose RSASSA-PSS parameters ask for a longer salt than TLS signs with (BL-7258, measured).</summary>
    public const string OpenSslPssSaltTooSmall = "error:1C8000AC:Provider routines::pss saltlen too small";

    /// <summary>OpenSSL's error string for a server's DHE prime below the security level.</summary>
    public const string OpenSslDhKeyTooSmall = "error:0A00018A:SSL routines::dh key too small";

    /// <summary>
    /// The OpenSSL build's message for exit 58 when the <c>--cert-type P12</c> file opens but its certificate's key is below the
    /// security level (measured with curl 8.24.0, ADR-1734).
    /// </summary>
    public const string OpenSslPkcs12ClientKeyTooSmall = $"could not load PKCS12 client certificate, OpenSSL error {OpenSslClientKeyTooSmall}";

    /// <summary>
    /// The OpenSSL build's message for a <c>--cert-type P12</c> file that holds no private key, or no certificate of it (BL-7257 and
    /// BL-7305, measured with curl 8.24.0).
    /// </summary>
    public const string OpenSslPkcs12ClientCertificateMissing =
        "could not load PKCS12 client certificate, OpenSSL error error:0A0C0102:SSL routines::passed a null parameter";

    /// <summary>The LibreSSL build's message for exit 58 when a <c>--cert-type P12</c> file has no MAC (BL-7316, measured with curl 8.24.0, as the five after it).</summary>
    public const string LibreSslPkcs12MacAbsent =
        "could not parse PKCS12 file, check password, LibreSSL error error:23FFF06C:PKCS12 routines:CRYPTO_internal:mac absent";

    /// <summary>The LibreSSL build's message for exit 58 when a <c>--cert-type P12</c> file's MAC is PBMAC1.</summary>
    public const string LibreSslPkcs12MacUnknown =
        "could not parse PKCS12 file, check password, LibreSSL error error:23FFF076:PKCS12 routines:CRYPTO_internal:unknown digest algorithm";

    /// <summary>The LibreSSL build's message for exit 58 when the passphrase, or its absence, does not open the <c>--cert-type P12</c> file.</summary>
    public const string LibreSslPkcs12PassphraseBad =
        "could not parse PKCS12 file, check password, LibreSSL error error:23FFF071:PKCS12 routines:CRYPTO_internal:mac verify failure";

    /// <summary>The LibreSSL build's message for exit 58 when a <c>--cert-type P12</c> file is under a cipher LibreSSL does not have.</summary>
    public const string LibreSslPkcs12CipherUnsupported =
        "could not parse PKCS12 file, check password, LibreSSL error error:06FFF06B:digital envelope routines:CRYPTO_internal:unsupported cipher";

    /// <summary>The LibreSSL build's message for exit 58 when a <c>--cert-type P12</c> file is under SM4 in CTR mode.</summary>
    public const string LibreSslPkcs12CipherParameterError =
        "could not parse PKCS12 file, check password, LibreSSL error error:06FFF07A:digital envelope routines:CRYPTO_internal:cipher parameter error";

    /// <summary>The LibreSSL build's message for exit 58 when a <c>--cert-type P12</c> file holds no private key, or no certificate of it.</summary>
    public const string LibreSslPkcs12ClientCertificateMissing =
        "could not load PKCS12 client certificate, LibreSSL error error:14FFF043:SSL routines:(UNKNOWN)SSL_internal:passed a null parameter";

    /// <summary>LibreSSL's error string for a client certificate with a key of a type it knows but does not sign with in TLS (measured with curl 8.24.0, BL-7308).</summary>
    public const string LibreSslUnknownCertificateType = "error:14FFF0F7:SSL routines:(UNKNOWN)SSL_internal:unknown certificate type";

    /// <summary>LibreSSL's error string for a certificate with a key of an algorithm it does not know (measured with curl 8.24.0, BL-7308).</summary>
    public const string LibreSslUnsupportedAlgorithm = "error:06FFF09C:digital envelope routines:CRYPTO_internal:unsupported algorithm";

    /// <summary>The LibreSSL build's message for exit 58: the PEM <c>--cert</c> file did not load.</summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <param name="libreSslError">LibreSSL's error string.</param>
    /// <returns>The message curl prints.</returns>
    public static string LibreSslClientCertificateNotLoaded(string clientCertificateFile, string libreSslError) =>
        $"could not load PEM client certificate from {clientCertificateFile}, LibreSSL error {libreSslError}, (no key found, wrong passphrase, or wrong file format?)";

    /// <summary>The LibreSSL build's message for exit 58: the <c>--cert-type DER</c> file did not load.</summary>
    /// <param name="clientCertificateFile">The certificate file, as split from <c>--cert</c>.</param>
    /// <param name="libreSslError">LibreSSL's error string.</param>
    /// <returns>The message curl prints.</returns>
    public static string LibreSslDerClientCertificateNotLoaded(string clientCertificateFile, string libreSslError) =>
        $"could not load ASN1 client certificate from {clientCertificateFile}, LibreSSL error {libreSslError}, (no key found, wrong passphrase, or wrong file format?)";

    /// <summary>
    /// The LibreSSL build's message for exit 58: the <c>--cert-type P12</c> file's certificate has a key LibreSSL does not sign with. It
    /// reads the key first, so one it does not know ends the reading of the file.
    /// </summary>
    /// <param name="libreSslError"><see cref="LibreSslUnknownCertificateType" /> or <see cref="LibreSslUnsupportedAlgorithm" />.</param>
    /// <returns>The message curl prints.</returns>
    public static string LibreSslPkcs12ClientCertificateRefused(string libreSslError) =>
        libreSslError == LibreSslUnsupportedAlgorithm
            ? $"could not parse PKCS12 file, check password, LibreSSL error {libreSslError}"
            : $"could not load PKCS12 client certificate, LibreSSL error {libreSslError}";

    /// <summary>
    /// The OpenSSL build's message for exit 43: <c>--cert-type</c> names no type it knows.
    /// </summary>
    /// <param name="certificateType">The <c>--cert-type</c> value as given.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslClientCertificateTypeUnsupported(string certificateType) =>
        $"not supported file type '{certificateType}' for certificate";

    /// <summary>The OpenSSL build's message for exit 58: <c>--cert-type ENG</c>.</summary>
    public const string OpenSslClientCertificateEngineNotSet = "crypto engine not set, cannot load certificate";

    /// <summary>
    /// The OpenSSL build's message for exit 58: a <c>pkcs11:</c> certificate or key of type
    /// <c>ENG</c> or <c>PROV</c>, which makes OpenSSL 3 try to load the pkcs11 provider, on a
    /// system without one (curl 8.18.0 with OpenSSL 3.5.5, measured 2026-10-15, BL-2349).
    /// </summary>
    public const string OpenSslPkcs11ProviderNotLoaded =
        "Failed to initialize provider: error:12800067:DSO support routines::could not load the shared library";

    /// <summary>The OpenSSL build's message for exit 58: <c>--cert-type PROV</c>.</summary>
    public const string OpenSslClientCertificateProviderNotSet = "crypto provider not set, cannot load certificate";

    /// <summary>
    /// The OpenSSL build's message for exit 43: <c>--key-type</c> names no type it knows.
    /// </summary>
    public const string OpenSslPrivateKeyTypeUnsupported = "not supported file type for private key";

    /// <summary>The OpenSSL build's message for exit 58: <c>--key-type ENG</c>.</summary>
    public const string OpenSslPrivateKeyEngineNotSet = "crypto engine not set, cannot load private key";

    /// <summary>The OpenSSL build's message for exit 58: <c>--key-type PROV</c>.</summary>
    public const string OpenSslPrivateKeyProviderNotSet = "crypto provider not set, cannot load private key";

    /// <summary>The OpenSSL build's message for exit 58: <c>--key-type P12</c>.</summary>
    public const string OpenSslPrivateKeyTypePkcs12Refused = "file type P12 for private key not supported";

    /// <summary>
    /// The Schannel build's message for exit 59: a <c>--ciphers</c> entry names no ALG_ID
    /// (ADR-0011, ADR-0896).
    /// </summary>
    public const string SchannelCipherListRefused = "schannel: Failed setting algorithm cipher list";

    /// <summary>
    /// The Schannel build's message for exit 35 when <c>--tlsv1.3</c> is given with a
    /// <c>--ciphers</c> list (BL-5134).
    /// </summary>
    public const string SchannelTls13WithCipherList =
        "schannel: TLS 1.3 is not supported with a cipher list; remove the cipher list or allow a lower TLS version";

    /// <summary>
    /// The Schannel build's message for exit 35 when AcquireCredentialsHandle accepts none of
    /// the <c>--ciphers</c> algorithms (ADR-0896, measured with curl 8.22.0).
    /// </summary>
    public const string SchannelAlgorithmMismatch =
        "schannel: AcquireCredentialsHandle failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    /// <summary>
    /// The Schannel build's message for exit 35 when a version is left but no cipher suite or group for it: Schannel gives the
    /// credential and then no ClientHello (the status measured on Windows 11 with every suite's key exchange turned off, ADR-2042).
    /// </summary>
    public const string SchannelNothingToOffer =
        "schannel: initial InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    /// <summary>
    /// The OpenSSL build's message for exit 59: no entry of the <c>--ciphers</c> list names a
    /// TLS 1.2-and-below suite it knows.
    /// </summary>
    /// <param name="ciphers">The <c>--ciphers</c> value, verbatim.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslCipherListUnusable(string ciphers) =>
        $"failed setting cipher list: {ciphers}";

    /// <summary>
    /// The OpenSSL build's message for exit 59: no entry of the <c>--tls13-ciphers</c> list
    /// names a TLS 1.3 suite.
    /// </summary>
    /// <param name="tls13Ciphers">The <c>--tls13-ciphers</c> value, verbatim.</param>
    /// <returns>The message curl prints.</returns>
    public static string OpenSslTls13CipherSuiteUnusable(string tls13Ciphers) =>
        $"failed setting TLS 1.3 cipher suite: {tls13Ciphers}";

    // OpenSSL reports a failed trust before a failed validity period.
    private static string OpenSslVerifyError(X509Chain? chain) =>
        chain is { ChainElements.Count: > 0 } ? OpenSslBuiltChainError(chain) : OpenSslEmptyChainError(chain);

    private static string OpenSslEmptyChainError(X509Chain? chain) =>
        CertificateChainBuild.EndedAsUnspecified(chain)
            ? UnspecifiedVerifyError
            : "unable to get local issuer certificate (20)";

    private static string OpenSslBuiltChainError(X509Chain chain)
    {
        var status = OpenSslVerifyResult.StatusOf(chain);
        if (RefusesPurposeOfATrustedChain(status, chain))
        {
            return "unsuitable certificate purpose (26)";
        }

        return OpenSslTrustedChainFaultError(status, OpenSslVerifyResult.CertificatesOf(chain), chain.ChainPolicy.VerificationTime.ToUniversalTime())
            ?? OpenSslTrustError(chain);
    }

    /// <summary>
    /// The OpenSSL build's verify result for a chain it could build to a trusted root but whose
    /// issuer may not act as a CA, whose path length is exceeded, whose signature does not verify, which is out of date
    /// or which names a host outside a permitted subtree (BL-5104, ADR-1997).
    /// </summary>
    /// <param name="status">Every status flag of the chain, combined.</param>
    /// <param name="certificates">The chain's certificates, the server's own first.</param>
    /// <param name="moment">The moment, in UTC, the chain was built for.</param>
    /// <returns>The verify result as <c>text (code)</c>, or <see langword="null" /> when none applies.</returns>
    internal static string? OpenSslTrustedChainFaultError(X509ChainStatusFlags status, IReadOnlyList<X509Certificate2> certificates, DateTime moment)
    {
        if ((status & (X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.PartialChain)) != X509ChainStatusFlags.NoError)
        {
            return null;
        }

        var pathLengthExceeded = OpenSslVerifyResult.ExceedsAPathLength(certificates);
        return OpenSslVerifyResult.OfTrustedChainFault(status, pathLengthExceeded, OpenSslVerifyResult.IsAnyNotYetValid(certificates, moment)) is { } code
            ? string.Create(CultureInfo.InvariantCulture, $"{OpenSslChainCheckErrorTexts[code]} ({code})")
            : null;
    }

    // OpenSSL checks trust (errors 18, 19, 20) before purpose, so only a chain it trusts is refused for purpose (BL-5062).
    private static bool RefusesPurposeOfATrustedChain(X509ChainStatusFlags status, X509Chain chain) =>
        (status & (X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.PartialChain)) == X509ChainStatusFlags.NoError
        && (status.HasFlag(X509ChainStatusFlags.NotValidForUsage) || OpenSslKeyUsageRefusal.ForbidsServerUse(chain.ChainElements[0].Certificate));

    // curl's Schannel build checks the chain's trust errors in this order. An untrusted root
    // is also what anything else, or no chain at all, is reported as.
    private static string SchannelCaCertificateFileChainError(X509Chain? chain) =>
        SchannelCaCertificateFileChainError(ChainStatus(chain));

    private const X509ChainStatusFlags SchannelStatusesThatAreNotNamedByValue =
        X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation;

    internal static string SchannelCaCertificateFileChainError(X509ChainStatusFlags status)
    {
        if (status.HasFlag(X509ChainStatusFlags.Revoked))
        {
            return SchannelChainRevoked;
        }

        if (status.HasFlag(X509ChainStatusFlags.PartialChain))
        {
            return SchannelChainIncomplete;
        }

        return SchannelChainErrorOfUntrustedOrUnknownStatus(status);
    }

    // An untrusted root is named before the raw trust-error mask (BL-5062); any other status
    // is named by its CERT_TRUST_* value, which .NET's flags share (BL-5032).
    private static string SchannelChainErrorOfUntrustedOrUnknownStatus(X509ChainStatusFlags status)
    {
        var specific = status & ~SchannelStatusesThatAreNotNamedByValue;
        if (status.HasFlag(X509ChainStatusFlags.UntrustedRoot))
        {
            return SchannelCaCertificateFileAnchorsNothing;
        }

        // Out of date is named only once the chain is complete and its anchor trusted (STD-311).
        if (status.HasFlag(X509ChainStatusFlags.NotTimeValid))
        {
            return SchannelChainNotTimeValid;
        }

        // curl checks the unknown or offline revocation status before the raw mask (BL-5103).
        if ((status & (X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation)) != X509ChainStatusFlags.NoError)
        {
            return SchannelRevocationStatusUnknown;
        }

        return specific != X509ChainStatusFlags.NoError
            ? string.Create(CultureInfo.InvariantCulture, $"schannel: error 0x{(int)specific:x8}")
            : SchannelCaCertificateFileAnchorsNothing;
    }

    private static X509ChainStatusFlags ChainStatus(X509Chain? chain) =>
        chain?.ChainStatus.Aggregate(X509ChainStatusFlags.NoError, (all, next) => all | next.Status) ?? X509ChainStatusFlags.NoError;

    private static string OpenSslTrustError(X509Chain chain)
    {
        var elements = chain.ChainElements;
        var last = elements[^1].Certificate;
        if (!last.SubjectName.RawData.AsSpan().SequenceEqual(last.IssuerName.RawData))
        {
            return "unable to get local issuer certificate (20)";
        }

        return elements.Count == 1 ? "self-signed certificate (18)" : "self-signed certificate in certificate chain (19)";
    }

    // curl's OpenSSL build shows an IPv6 target in brackets except an IPv4-mapped one (CGR-227).
    private static bool IsBracketedByCurl(string host) =>
        IPAddress.TryParse(host, out var address)
        && address.AddressFamily == AddressFamily.InterNetworkV6
        && !address.IsIPv4MappedToIPv6;

    private static AddressFamily? ToIpAddressFamily(string host) =>
        IPAddress.TryParse(host, out var address) ? address.AddressFamily : null;

    private static string DescribeTarget(string host) => ToIpAddressFamily(host) switch
    {
        null => "hostname",
        AddressFamily.InterNetworkV6 => "IPv6 address",
        _ => "IPv4 address",
    };

    private static X509SubjectAlternativeNameExtension? FindAlternativeNames(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().FirstOrDefault();

    // The message of the failed read or write that ended the handshake: the proxy's end of the HTTP/2 tunnel it ran in (STD-523),
    // or a socket error, which curl names a send's when the write found it (measured with curl 8.24.0, BL-7357).
    private static string? SocketFailure(Exception exception, FrozenDictionary<SocketError, string> socketErrorTexts)
    {
        if (FindInnerException<HttpProxyTunnelEndedException>(exception) is { } tunnelEnd)
        {
            return tunnelEnd.CurlMessage;
        }

        var socketError = FindInnerException<SocketException>(exception);
        return socketError is null
            ? null
            : $"{(exception is HandshakeWriteFailedException ? "Send" : "Recv")} failure: {socketErrorTexts.GetValueOrDefault(socketError.SocketErrorCode, socketError.Message)}";
    }

    internal static bool IsMalformedFrame(Exception exception) =>
        exception.Message.Contains(MalformedFrameNamed, StringComparison.Ordinal)
        || (exception.InnerException is { } inner && IsMalformedFrame(inner));

    // A SocketException is a Win32Exception too, but its code is a Winsock error, not a security status.
    private static Win32Exception? FindSecurityStatus(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is Win32Exception and not SocketException)
            {
                return (Win32Exception)current;
            }
        }

        return null;
    }

    private static T? FindInnerException<T>(Exception exception)
        where T : Exception
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is T found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary><c>SSL_write</c>'s line in curl's OpenSSL build for a write after a reset (measured with curl 8.24.0, BL-7597).</summary>
    internal const string OpenSslWriteAfterResetFailure =
        "OpenSSL SSL_write: OpenSSL/3.5.5: error:80000020:system library::Broken pipe, errno 32";

    /// <summary><c>SSL_write</c>'s line in curl's OpenSSL build for a write after an end without <c>close_notify</c> (measured with curl 8.24.0, BL-7597).</summary>
    internal const string OpenSslWriteAfterEndFailure = "OpenSSL SSL_write: SSL_ERROR_SYSCALL, errno 0";
}

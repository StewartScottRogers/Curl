using System.Collections.Frozen;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The security status curl 8.23.0's Schannel build reports when the server answers the ClientHello
/// with an alert (STD-331, measured with <c>C:\Windows\System32\curl.exe</c> against a server that
/// sent one alert record and closed): Schannel turns each fatal alert into a status, and curl prints
/// the status's name, its code in lower-case hex and the system's text for it. A fatal alert with no
/// entry here is <c>SEC_E_ILLEGAL_MESSAGE</c>, whose text curl replaces with its own.
/// </summary>
internal static class SchannelReceivedAlertStatuses
{
    private static readonly string CertificateUnknown =
        Line("SEC_E_CERT_UNKNOWN", 0x80090327, "An unknown error occurred while processing the certificate.");

    // The alerts Schannel does not turn into SEC_E_ILLEGAL_MESSAGE, each as curl prints its line.
    private static readonly FrozenDictionary<TlsAlertDescription, string> FatalAlertLines = new Dictionary<TlsAlertDescription, string>
    {
        [TlsAlertDescription.BadRecordMac] = Line("SEC_E_MESSAGE_ALTERED", 0x8009030f, "The message or signature supplied for verification has been altered"),
        [(TlsAlertDescription)30] = Line("SEC_E_MESSAGE_ALTERED", 0x8009030f, "The message or signature supplied for verification has been altered"),
        [(TlsAlertDescription)21] = Line("SEC_E_DECRYPT_FAILURE", 0x80090330, "The specified data could not be decrypted."),
        [TlsAlertDescription.DecryptError] = Line("SEC_E_DECRYPT_FAILURE", 0x80090330, "The specified data could not be decrypted."),
        [TlsAlertDescription.BadCertificate] = CertificateUnknown,
        [TlsAlertDescription.UnsupportedCertificate] = CertificateUnknown,
        [TlsAlertDescription.CertificateUnknown] = CertificateUnknown,
        [TlsAlertDescription.CertificateRevoked] = Line("CRYPT_E_REVOKED", 0x80092010, "The certificate is revoked."),
        [TlsAlertDescription.CertificateExpired] = Line("SEC_E_CERT_EXPIRED", 0x80090328, "The received certificate has expired."),
        [TlsAlertDescription.UnknownCa] = TlsFailureMessages.SchannelUntrustedRoot,
        [TlsAlertDescription.AccessDenied] = Line("SEC_E_LOGON_DENIED", 0x8009030c, "The logon attempt failed"),
        [TlsAlertDescription.ProtocolVersion] = Line("SEC_E_UNSUPPORTED_FUNCTION", 0x80090302, "The function requested is not supported"),
        [TlsAlertDescription.InsufficientSecurity] = Line("SEC_E_ALGORITHM_MISMATCH", 0x80090331, "The client and server cannot communicate, because they do not possess a common algorithm."),
        [TlsAlertDescription.InternalError] = Line("SEC_E_INTERNAL_ERROR", 0x80090304, "The Local Security Authority cannot be contacted"),
        [TlsAlertDescription.NoApplicationProtocol] = Line("Unknown error", 0x80090367, "No common application protocol exists between the client and the server. Application protocol negotiation failed."),
    }.ToFrozenDictionary();

    // curl's text for a close_notify that is only a warning: SEC_I_CONTEXT_EXPIRED, an informational status.
    private const string ContextExpired =
        "schannel: next InitializeSecurityContext failed: SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.";


    /// <summary>The line curl prints for a fatal alert the server sent, or <see langword="null" /> for the alerts that are <c>SEC_E_ILLEGAL_MESSAGE</c>.</summary>
    /// <param name="alert">The alert's description.</param>
    /// <returns>The message, or <see langword="null" />.</returns>
    internal static string? FatalAlertLine(TlsAlertDescription alert) => FatalAlertLines.GetValueOrDefault(alert);

    /// <summary>
    /// The line curl prints when such an alert ends a read after the handshake: the same statuses, each after the read's own
    /// words (measured with curl 8.24.0's Schannel build and a TLS 1.3 server that sent 28 alerts in turn, BL-7586).
    /// </summary>
    /// <param name="alert">The alert's description.</param>
    /// <returns>The message, or <see langword="null" /> for the alerts that are <c>SEC_E_ILLEGAL_MESSAGE</c>.</returns>
    internal static string? FatalReadAlertLine(TlsAlertDescription alert) =>
        FatalAlertLine(alert)?.Replace(HandshakeWords, string.Empty, StringComparison.Ordinal).Replace("schannel: ", "schannel: failed to read data from server: ", StringComparison.Ordinal);

    private const string HandshakeWords = "next InitializeSecurityContext failed: ";

    /// <summary>The line curl prints for a warning alert the server sent: <c>SEC_I_CONTEXT_EXPIRED</c> for <c>close_notify</c>, otherwise <see langword="null" /> (no status was returned).</summary>
    /// <param name="alert">The alert's description.</param>
    /// <returns>The message, or <see langword="null" />.</returns>
    internal static string? WarningAlertLine(TlsAlertDescription alert) => alert == TlsAlertDescription.CloseNotify ? ContextExpired : null;

    private static string Line(string name, uint code, string systemText) =>
        $"schannel: {HandshakeWords}{name} (0x{code:x8}) - {systemText}";
}

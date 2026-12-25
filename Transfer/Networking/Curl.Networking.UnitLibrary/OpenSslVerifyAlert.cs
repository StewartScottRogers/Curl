using System.Collections.Frozen;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The alert OpenSSL's client sends when it refuses the server's chain inside the handshake, by the verify result
/// that refused it: OpenSSL's <c>ssl_x509err2alert</c> table (<c>ssl/statem/statem_lib.c</c>). curl 8.24.0's
/// OpenSSL build verifies the chain there, so a server whose chain fails gets <c>unknown_ca</c> for an issuer it
/// cannot find, <c>certificate_expired</c> for an expired certificate, <c>certificate_revoked</c> for one a
/// <c>--crlfile</c> list revokes and <c>unsupported_certificate</c> for one not meant for a server (measured with
/// curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1 against <c>openssl s_server</c>, STD-471, BL-6880).
/// </summary>
internal static class OpenSslVerifyAlert
{
    // X509_V_ERR_* code to SSL_AD_*; a code not listed is certificate_unknown, OpenSSL's last entry.
    private static readonly FrozenDictionary<long, TlsAlertDescription> Alerts = new Dictionary<long, TlsAlertDescription>
    {
        [1] = TlsAlertDescription.InternalError,
        [2] = TlsAlertDescription.UnknownCa,
        [3] = TlsAlertDescription.UnknownCa,
        [4] = TlsAlertDescription.BadCertificate,
        [5] = TlsAlertDescription.BadCertificate,
        [6] = TlsAlertDescription.BadCertificate,
        [7] = TlsAlertDescription.DecryptError,
        [8] = TlsAlertDescription.DecryptError,
        [9] = TlsAlertDescription.BadCertificate,
        [10] = TlsAlertDescription.CertificateExpired,
        [11] = TlsAlertDescription.BadCertificate,
        [12] = TlsAlertDescription.CertificateExpired,
        [13] = TlsAlertDescription.BadCertificate,
        [14] = TlsAlertDescription.BadCertificate,
        [15] = TlsAlertDescription.BadCertificate,
        [16] = TlsAlertDescription.BadCertificate,
        [17] = TlsAlertDescription.InternalError,
        [18] = TlsAlertDescription.UnknownCa,
        [19] = TlsAlertDescription.UnknownCa,
        [20] = TlsAlertDescription.UnknownCa,
        [21] = TlsAlertDescription.UnknownCa,
        [22] = TlsAlertDescription.UnknownCa,
        [23] = TlsAlertDescription.CertificateRevoked,
        [24] = TlsAlertDescription.UnknownCa,
        [25] = TlsAlertDescription.UnknownCa,
        [26] = TlsAlertDescription.UnsupportedCertificate,
        [27] = TlsAlertDescription.BadCertificate,
        [28] = TlsAlertDescription.BadCertificate,
        [33] = TlsAlertDescription.UnknownCa,
        [50] = TlsAlertDescription.HandshakeFailure,
        [62] = TlsAlertDescription.BadCertificate,
        [63] = TlsAlertDescription.BadCertificate,
        [64] = TlsAlertDescription.BadCertificate,
        [65] = TlsAlertDescription.BadCertificate,
        [66] = TlsAlertDescription.BadCertificate,
        [67] = TlsAlertDescription.BadCertificate,
        [68] = TlsAlertDescription.BadCertificate,
        [69] = TlsAlertDescription.InternalError,
        [70] = TlsAlertDescription.InternalError,
        [79] = TlsAlertDescription.UnknownCa,
    }.ToFrozenDictionary();

    /// <summary>Gets the alert OpenSSL's client sends for a chain refused with <paramref name="verifyResult" />.</summary>
    /// <param name="verifyResult">The <c>X509_V_ERR_*</c> code the chain was refused with, or <see langword="null" /> for none.</param>
    /// <returns>The alert; <c>certificate_unknown</c> for a code OpenSSL's table does not list.</returns>
    internal static TlsAlertDescription Of(long? verifyResult) =>
        verifyResult is { } code ? Alerts.GetValueOrDefault(code, TlsAlertDescription.CertificateUnknown) : TlsAlertDescription.CertificateUnknown;
}

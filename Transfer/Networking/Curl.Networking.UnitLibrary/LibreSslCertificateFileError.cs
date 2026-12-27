namespace Curl.Networking;

/// <summary>
/// LibreSSL's error string for a <c>--cert</c> file that did not load, in place of the OpenSSL one for the same failure (measured
/// with curl 8.24.0 for Windows over HTTP/3, BL-7367).
/// </summary>
internal static class LibreSslCertificateFileError
{
    private const string Asn1 = ":asn1 encoding routines:CRYPTO_internal:";

    private const string Pem = ":PEM routines:CRYPTO_internal:";

    private const string PermissionDenied = "error:02FFF00D:system library:func(4095):Permission denied";

    private static readonly Dictionary<string, string> ByOpenSslError = new()
    {
        [TlsFailureMessages.OpenSslNoSuchFile] = "error:02FFF002:system library:func(4095):No such file or directory",
        [TlsFailureMessages.OpenSslIsADirectory] = PermissionDenied,
        [TlsFailureMessages.OpenSslPermissionDenied] = PermissionDenied,
        [TlsFailureMessages.OpenSslNoStartLine] = "error:09FFF06C" + Pem + "no start line",
        [TlsFailureMessages.OpenSslBadEndLine] = "error:09FFF066" + Pem + "bad end line",
        [TlsFailureMessages.OpenSslBadBase64Decode] = "error:09FFF064" + Pem + "bad base64 decode",
        [TlsFailureMessages.OpenSslWrongTag] = "error:0DFFF0A8" + Asn1 + "wrong tag",
        [TlsFailureMessages.OpenSslNotEnoughData] = "error:0DFFF08E" + Asn1 + "not enough data",
        [TlsFailureMessages.OpenSslAsn1Lib] = "error:0DFFF07B" + Asn1 + "header too long",
    };

    /// <summary>
    /// LibreSSL's words for the failure, or <see langword="null" /> where another library is matched or LibreSSL's have not been
    /// measured.
    /// </summary>
    public static string? Of(ClientCertificateLibrary library, string openSslError) =>
        library == ClientCertificateLibrary.LibreSsl ? ByOpenSslError.GetValueOrDefault(openSslError) : null;
}

namespace Curl.Networking;

/// <summary>
/// The security level the OpenSSL build's certificate checks run at (<c>SSL_CTX_get_security_level</c>):
/// a certificate below it in key or signature strength fails verification with 66, 67 or 68
/// (<see cref="CertificateSecurityLevel" />; STD-519, BL-6975, ADR-1684).
/// </summary>
internal static class OpenSslSecurityLevel
{
    /// <summary>
    /// OpenSSL's built-in level since 3.2, which curl never changes (measured with curl 8.24.0 on OpenSSL
    /// 3.5.10 and 4.1.1: a 1024-bit RSA key is refused, a 2048-bit one is not); the system's <c>openssl.cnf</c> can.
    /// </summary>
    internal const int Default = 2;

    /// <summary>Returns the level a handshake with these options verifies certificates at.</summary>
    /// <param name="options">The handshake's options, the origin's or an HTTPS proxy's.</param>
    /// <returns>
    /// The level the last applied <c>@SECLEVEL=</c> command of <c>--ciphers</c> sets, else
    /// <see cref="OfSystem" />. Under <c>--tlsv1.3</c> curl never hands OpenSSL the cipher list, so its
    /// command sets nothing (measured with curl 8.24.0).
    /// </returns>
    internal static int Of(TlsClientOptions options) =>
        options.Ciphers is null || options.MinimumVersion is TlsVersion.Tls13
            ? OfSystem(options)
            : OpenSslCipherString.SecurityLevelIn(options.Ciphers) ?? OfSystem(options);

    /// <summary>Returns the level a handshake whose cipher options set none runs at.</summary>
    /// <param name="options">The handshake's options.</param>
    /// <returns>The level the system's <c>openssl.cnf</c> sets, else <see cref="Default" />.</returns>
    internal static int OfSystem(TlsClientOptions options) => options.SystemPolicy.SecurityLevel ?? Default;
}

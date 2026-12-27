namespace Curl.Protocol.Abstractions;

/// <summary>
/// The trust a TLS connection is set up with before its handshake, reported through
/// <see cref="ITransferEvents.ReportTlsTrust" /> (ADR-0085).
/// </summary>
/// <remarks>
/// curl's OpenSSL build words it as <c>SSL Trust: peer verification disabled</c>, or
/// <c>SSL Trust Anchors:</c> and one line per source of trust anchors; its Schannel build as
/// whether a client certificate is picked automatically and whether the target is an IP address.
/// </remarks>
public sealed record TlsTrustEvent
{
    /// <summary>
    /// Gets a value indicating whether the peer's certificate is verified; <see langword="false" />
    /// with <c>-k</c> or <c>--proxy-insecure</c>.
    /// </summary>
    public required bool VerifiesPeer { get; init; }

    /// <summary>
    /// Gets a value indicating whether trust anchors come from a certificate blob given in
    /// memory (<c>CURLOPT_CAINFO_BLOB</c>), which overrides <see cref="CaCertificateFile" />.
    /// </summary>
    public bool HasCaCertificateBlob { get; init; }

    /// <summary>
    /// Gets the file trust anchors are loaded from (<c>--cacert</c>, or the build's default
    /// bundle), or <see langword="null" /> when there is none.
    /// </summary>
    public string? CaCertificateFile { get; init; }

    /// <summary>
    /// Gets the directory trust anchors are loaded from (<c>--capath</c>), or
    /// <see langword="null" /> when there is none.
    /// </summary>
    public string? CaCertificateDirectory { get; init; }

    /// <summary>
    /// Gets the file certificate revocation lists are loaded from (<c>--crlfile</c>), or
    /// <see langword="null" /> when there is none.
    /// </summary>
    public string? CertificateRevocationListFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether the trust anchors could not be loaded, so no source is named: curl's OpenSSL
    /// build names a <c>CAfile</c> only once it has loaded it, and writes its failure text in its place (STD-451).
    /// </summary>
    public bool TrustAnchorsFailedToLoad { get; init; }

    /// <summary>
    /// Gets a value indicating whether the handshake with the HTTPS proxy the connection goes through was verified against the
    /// same anchors, which curl's OpenSSL build then does not name again (ADR-1998).
    /// </summary>
    public bool TrustAnchorsAlreadyNamed { get; init; }

    /// <summary>
    /// Gets a value indicating whether trust anchors come from Windows' ROOT and CA system
    /// stores, which curl's builds name as <c>Native: Windows System Stores ROOT+CA</c>.
    /// </summary>
    public bool UsesWindowsSystemStores { get; init; }

    /// <summary>
    /// Gets a value indicating whether a CA file that cannot be used was passed over, with the CA directory beside it, since
    /// the Windows stores are trusted too (<c>--ca-native</c> over QUIC), which curl words as
    /// <c>error setting certificate verify locations, continuing anyway</c> (ADR-1867).
    /// </summary>
    public bool UnusableCaCertificatesIgnored { get; init; }

    /// <summary>
    /// Gets a value indicating whether the trust is a QUIC connect's (HTTP/3), which on
    /// Windows curl.se's LibreSSL build words rather than the Schannel build (ADR-0144).
    /// </summary>
    public bool IsQuic { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client may present a certificate the operating
    /// system picks by itself (<c>--ssl-auto-client-cert</c>, <c>--proxy-ssl-auto-client-cert</c>),
    /// which curl's Schannel build words as <c>schannel: enabled automatic use of client certificate</c>.
    /// </summary>
    public bool UsesAutomaticClientCertificate { get; init; }

    /// <summary>
    /// Gets a value indicating whether the handshake's target host is an IPv4 or IPv6 address
    /// rather than a host name, which curl's Schannel build words as
    /// <c>schannel: using IP address, SNI is not supported by OS.</c>
    /// </summary>
    public bool TargetsIpAddress { get; init; }

    /// <summary>
    /// Gets a value indicating whether an earlier handshake of the run to the same peer already
    /// acquired the credential handle this one shares, which curl's Schannel build words as
    /// <c>schannel: reusing existing credential handle</c> (CGR-290).
    /// </summary>
    public bool ReusesCredentialHandle { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>--ciphers</c> gave a list to a handshake that would offer TLS 1.3 beside an
    /// earlier version, which in curl's Schannel build is an ALG_ID list and makes it print its <c>schannel: WARNING:</c> line that the
    /// version negotiated is less secure than TLS 1.3 (BL-4993).
    /// </summary>
    public bool HasCipherList { get; init; }

    /// <summary>
    /// Gets the <c>--ciphers</c> list curl's OpenSSL build applies, verbatim, which it words as
    /// <c>Cipher selection: &lt;list&gt;</c> before the trust lines; <see langword="null" /> when
    /// none was given or when TLS 1.3 is the lowest version offered, where curl applies none
    /// (<c>ossl_init_ssl</c>, STD-372).
    /// </summary>
    public string? CipherSelection { get; init; }

    /// <summary>
    /// Gets the <c>--tls13-ciphers</c> list curl's OpenSSL build applies, verbatim, which it words
    /// as <c>TLS 1.3 cipher selection: &lt;list&gt;</c> after <see cref="CipherSelection" />;
    /// <see langword="null" /> when none was given or when the highest version offered is below TLS 1.3.
    /// </summary>
    public string? Tls13CipherSelection { get; init; }
}

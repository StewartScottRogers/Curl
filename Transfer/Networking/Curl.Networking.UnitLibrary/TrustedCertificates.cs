namespace Curl.Networking;

/// <summary>
/// Looks up the certificates a transfer's server chain may end at, for an extension that checks a chain the server sent
/// without its root (ADR-1782).
/// </summary>
public static class TrustedCertificates
{
    /// <summary>
    /// Gives the certificates of one name among those a TLS handshake with <paramref name="options" /> verifies a server
    /// against: <c>--cacert</c>'s in place of the system's roots, or the system's roots and <c>--capath</c>'s.
    /// </summary>
    /// <param name="subjectName">The DER encoding of the subject name.</param>
    /// <param name="options">The handshake's options.</param>
    /// <returns>
    /// The certificates' DER encodings; none under <c>-k</c>, which trusts nothing in particular, and none when
    /// <c>--cacert</c> cannot be read.
    /// </returns>
    public static IReadOnlyList<ReadOnlyMemory<byte>> Named(ReadOnlyMemory<byte> subjectName, TlsClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new ServerCertificateVerification(options, OperatingSystem.IsWindows(), TimeProvider.System).TrustedCertificatesNamed(subjectName);
    }
}

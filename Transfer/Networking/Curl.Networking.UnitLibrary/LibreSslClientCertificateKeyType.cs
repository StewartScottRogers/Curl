namespace Curl.Networking;

/// <summary>
/// Tells which client certificates LibreSSL has no type for, so that curl's Windows build refuses them when it dials HTTP/3 (BL-7308,
/// ADR-1914): it signs with RSA, RSASSA-PSS and EC keys alone.
/// </summary>
internal static class LibreSslClientCertificateKeyType
{
    private static readonly HashSet<string> Signing =
    [
        "1.2.840.113549.1.1.1", // rsaEncryption
        HandBuiltPrivateKeyReader.RsaSsaPssOid,
        "1.2.840.10045.2.1", // id-ecPublicKey
    ];

    // Keys it reads but has no certificate type for. Any other algorithm, Ed448 and ML-DSA among them, it does not know.
    private static readonly HashSet<string> KnownWithoutType =
    [
        "1.3.101.112", // Ed25519
        "1.2.840.10040.4.1", // DSA
    ];

    /// <summary>Finds what LibreSSL says of the certificates of a file.</summary>
    /// <param name="keyAlgorithmOids">The certificates' public key algorithms, the client's own first and then those sent after it.</param>
    /// <returns>LibreSSL's error string, or <see langword="null" /> when it takes them all. One sent after the client's needs no type.</returns>
    public static string? ErrorFor(IReadOnlyList<string> keyAlgorithmOids) =>
        KnownWithoutType.Contains(keyAlgorithmOids[0]) ? TlsFailureMessages.LibreSslUnknownCertificateType
        : keyAlgorithmOids.All(oid => Signing.Contains(oid) || KnownWithoutType.Contains(oid)) ? null
        : TlsFailureMessages.LibreSslUnsupportedAlgorithm;
}

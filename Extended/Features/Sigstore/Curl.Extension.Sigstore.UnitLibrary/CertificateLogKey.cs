namespace Curl.Extension.Sigstore;

/// <summary>A certificate transparency log whose signed certificate timestamps are trusted.</summary>
/// <param name="LogId">The log's ID, as its timestamps name it: the SHA-256 of its public key (RFC 6962 section 3.2).</param>
/// <param name="PublicKey">The log's public key, a DER <c>SubjectPublicKeyInfo</c>: ECDSA or RSA; any other key verifies nothing.</param>
/// <param name="ValidFor">When the log signed with the key.</param>
internal sealed record CertificateLogKey(byte[] LogId, byte[] PublicKey, ValidityPeriod ValidFor);

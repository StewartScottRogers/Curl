namespace Curl.Extension.Sigstore;

/// <summary>A transparency log whose signed entry timestamps are trusted.</summary>
/// <param name="LogId">The log's key ID, as its entries' <c>logId.keyId</c> names it: for Rekor v1, the SHA-256 of <paramref name="PublicKey" />.</param>
/// <param name="PublicKey">The log's public key, a DER <c>SubjectPublicKeyInfo</c>.</param>
/// <param name="ValidFor">When the log signed with the key.</param>
internal sealed record TransparencyLogKey(byte[] LogId, byte[] PublicKey, ValidityPeriod ValidFor);

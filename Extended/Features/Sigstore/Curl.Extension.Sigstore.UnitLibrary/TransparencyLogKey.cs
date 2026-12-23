using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.Sigstore;

/// <summary>
/// A transparency log whose signed entry timestamps and checkpoints are trusted. ECDSA keys (P-256, P-384 and P-521) and
/// Ed25519 keys are supported; any other key verifies nothing.
/// </summary>
/// <param name="LogId">The log's key ID, as its entries' <c>logId.keyId</c> names it: for Rekor v1, the SHA-256 of <paramref name="PublicKey" />.</param>
/// <param name="PublicKey">The log's public key, a DER <c>SubjectPublicKeyInfo</c>.</param>
/// <param name="ValidFor">When the log signed with the key.</param>
/// <param name="Name">The name the log signs its checkpoints with: its <c>baseUrl</c> without the scheme, such as <c>rekor.sigstore.dev</c>. Empty when the trusted root gives none, and then no checkpoint of the log verifies.</param>
internal sealed record TransparencyLogKey(byte[] LogId, byte[] PublicKey, ValidityPeriod ValidFor, string Name)
{
    private const int CheckpointKeyIdLength = 4;
    private const byte Ed25519SignatureType = 1;

    /// <summary>
    /// Gets the 4-byte key ID the log's checkpoint signatures carry (C2SP <c>signed-note</c>): for ECDSA the start of the
    /// SHA-256 of the DER key, for Ed25519 that of the name, a newline, the signature type 1 and the 32-byte key.
    /// </summary>
    public byte[] CheckpointKeyId =>
        SHA256.HashData(PublicKeySignature.Ed25519KeyIn(PublicKey) is { IsEmpty: false } key ? [.. Encoding.UTF8.GetBytes(Name), (byte)'\n', Ed25519SignatureType, .. key] : PublicKey)[..CheckpointKeyIdLength];

    /// <summary>Tells whether <paramref name="signature" /> is the log's over <paramref name="data" />.</summary>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature: DER for ECDSA, 64 bytes for Ed25519.</param>
    /// <returns><see langword="true" /> when it verifies with <see cref="PublicKey" />.</returns>
    public bool Verifies(byte[] data, byte[] signature) => PublicKeySignature.Verifies(PublicKey, data, signature);
}

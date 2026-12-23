using System.Security.Cryptography;
using System.Text;
using Curl.Cryptography;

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

    // RFC 8410: SEQUENCE { SEQUENCE { OID 1.3.101.112 }, BIT STRING of the 32-byte key }.
    private static readonly byte[] Ed25519KeyInfoStart = [0x30, 0x2a, 0x30, 0x05, 0x06, 0x03, 0x2b, 0x65, 0x70, 0x03, 0x21, 0x00];

    private ReadOnlySpan<byte> Ed25519PublicKey =>
        PublicKey.Length == Ed25519KeyInfoStart.Length + Ed25519.PublicKeySize && PublicKey.AsSpan().StartsWith(Ed25519KeyInfoStart)
            ? PublicKey.AsSpan(Ed25519KeyInfoStart.Length)
            : [];

    /// <summary>
    /// Gets the 4-byte key ID the log's checkpoint signatures carry (C2SP <c>signed-note</c>): for ECDSA the start of the
    /// SHA-256 of the DER key, for Ed25519 that of the name, a newline, the signature type 1 and the 32-byte key.
    /// </summary>
    public byte[] CheckpointKeyId =>
        SHA256.HashData(Ed25519PublicKey is { IsEmpty: false } key ? [.. Encoding.UTF8.GetBytes(Name), (byte)'\n', Ed25519SignatureType, .. key] : PublicKey)[..CheckpointKeyIdLength];

    /// <summary>Tells whether <paramref name="signature" /> is the log's over <paramref name="data" />.</summary>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature: DER for ECDSA, 64 bytes for Ed25519.</param>
    /// <returns><see langword="true" /> when it verifies with <see cref="PublicKey" />.</returns>
    public bool Verifies(byte[] data, byte[] signature)
    {
        if (Ed25519PublicKey is { IsEmpty: false } ed25519Key)
        {
            return signature.Length == Ed25519.SignatureSize && Ed25519.Verify(ed25519Key, data, signature);
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(PublicKey, out _);
            return EcdsaSignature.Verifies(key, data, signature);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}

using System.Security.Cryptography;
using Curl.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies signatures by a public key given as a DER <c>SubjectPublicKeyInfo</c>: ECDSA over P-256, P-384 and P-521
/// (<see cref="EcdsaSignature" />) and Ed25519. Any other key verifies nothing.
/// </summary>
internal static class PublicKeySignature
{
    // RFC 8410: SEQUENCE { SEQUENCE { OID 1.3.101.112 }, BIT STRING of the 32-byte key }.
    private static readonly byte[] Ed25519KeyInfoStart = [0x30, 0x2a, 0x30, 0x05, 0x06, 0x03, 0x2b, 0x65, 0x70, 0x03, 0x21, 0x00];

    /// <summary>Gives the 32 bytes of an Ed25519 key.</summary>
    /// <param name="publicKey">The DER <c>SubjectPublicKeyInfo</c>.</param>
    /// <returns>The key; empty when it is not an Ed25519 key.</returns>
    public static ReadOnlySpan<byte> Ed25519KeyIn(byte[] publicKey) =>
        publicKey.Length == Ed25519KeyInfoStart.Length + Ed25519.PublicKeySize && publicKey.AsSpan().StartsWith(Ed25519KeyInfoStart)
            ? publicKey.AsSpan(Ed25519KeyInfoStart.Length)
            : [];

    /// <summary>Verifies a signature.</summary>
    /// <param name="publicKey">The DER <c>SubjectPublicKeyInfo</c>.</param>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature: DER for ECDSA, 64 bytes for Ed25519.</param>
    /// <returns><see langword="true" /> when it verifies.</returns>
    public static bool Verifies(byte[] publicKey, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        if (Ed25519KeyIn(publicKey) is { IsEmpty: false } ed25519Key)
        {
            return signature.Length == Ed25519.SignatureSize && Ed25519.Verify(ed25519Key, data, signature);
        }

        using var ecdsa = EcdsaKeyIn(publicKey);
        return ecdsa is not null && EcdsaSignature.Verifies(ecdsa, data, signature);
    }

    /// <summary>Reads an ECDSA key.</summary>
    /// <param name="publicKey">The DER <c>SubjectPublicKeyInfo</c>.</param>
    /// <returns>The key, or <see langword="null" /> when it is not a readable ECDSA key.</returns>
    public static ECDsa? EcdsaKeyIn(byte[] publicKey)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            return null;
        }
    }
}

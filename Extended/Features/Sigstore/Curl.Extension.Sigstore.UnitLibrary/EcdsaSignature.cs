using System.Security.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies the ECDSA signatures of Sigstore's algorithm registry: DER signatures over the hash that goes with the key's
/// curve, SHA-256 for P-256, SHA-384 for P-384 and SHA-512 for P-521.
/// </summary>
internal static class EcdsaSignature
{
    /// <summary>Verifies <paramref name="signature" />.</summary>
    /// <param name="key">The public key.</param>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The DER signature.</param>
    /// <returns><see langword="true" /> when it verifies; <see langword="false" /> also for a curve of another size.</returns>
    public static bool Verifies(ECDsa key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) =>
        HashFor(key.KeySize) is { } hash && key.VerifyData(data, signature, hash, DSASignatureFormat.Rfc3279DerSequence);

    private static HashAlgorithmName? HashFor(int keySize) => keySize switch
    {
        256 => HashAlgorithmName.SHA256,
        384 => HashAlgorithmName.SHA384,
        521 => HashAlgorithmName.SHA512,
        _ => null,
    };
}

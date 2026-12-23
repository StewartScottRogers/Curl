using System.Security.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The public key of <c>--sigstore-key</c>, whose owner keeps the private key: no certificate vouches for it, the user does.
/// ECDSA (P-256, P-384 and P-521), Ed25519 and RSA (2048 bits or more, PKCS #1 v1.5 with SHA-256) keys are supported.
/// </summary>
/// <param name="PublicKey">The DER <c>SubjectPublicKeyInfo</c>.</param>
internal sealed record ManagedKey(byte[] PublicKey)
{
    private const int SmallestRsaKeySize = 2048;

    /// <summary>Reads a key.</summary>
    /// <param name="pem">The PEM text, whose first block must be a <c>PUBLIC KEY</c>.</param>
    /// <returns>The key, or <see langword="null" /> when it is not a readable key of a supported kind.</returns>
    public static ManagedKey? Parse(string pem)
    {
        if (!PemEncoding.TryFind(pem, out var fields) || pem[fields.Label] != "PUBLIC KEY")
        {
            return null;
        }

        var publicKey = Convert.FromBase64String(pem[fields.Base64Data]);
        using var ecdsa = PublicKeySignature.EcdsaKeyIn(publicKey);
        using var rsa = RsaKeyIn(publicKey);
        return ecdsa is not null || rsa is not null || !PublicKeySignature.Ed25519KeyIn(publicKey).IsEmpty ? new(publicKey) : null;
    }

    /// <summary>Verifies a signature.</summary>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature: DER for ECDSA.</param>
    /// <returns><see langword="true" /> when this key made it.</returns>
    public bool Verifies(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        using var rsa = RsaKeyIn(PublicKey);
        return rsa is null
            ? PublicKeySignature.Verifies(PublicKey, data, signature)
            : rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    private static RSA? RsaKeyIn(byte[] publicKey)
    {
        var key = RSA.Create();
        try
        {
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            if (key.KeySize >= SmallestRsaKeySize)
            {
                return key;
            }
        }
        catch (CryptographicException)
        {
            // Another kind of key: disposed of below, as one too small is.
        }

        key.Dispose();
        return null;
    }
}

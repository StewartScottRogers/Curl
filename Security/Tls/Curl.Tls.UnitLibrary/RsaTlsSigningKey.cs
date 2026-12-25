using System.Security.Cryptography;
using Curl.Cryptography;

namespace Curl.Tls;

/// <summary>
/// An RSA key that signs with RSA-PSS (the <c>rsa_pss_rsae_*</c> schemes, or
/// <c>rsa_pss_pss_*</c> for a key certified as RSASSA-PSS), in TLS 1.2 with PKCS #1 v1.5
/// (<c>rsa_pkcs1_*</c>), and in TLS 1.0 and 1.1 with the PKCS #1 block over MD5 and SHA-1
/// that carries no DigestInfo (RFC 2246 section 7.4.3). The BCL cannot make that one, nor
/// <c>rsa_pkcs1_sha224</c> (it does not compute SHA-224), nor RSA-PSS for a key whose parameters name another hash
/// for MGF1 than the signature's, so for those the key exports its private parameters and signs with
/// <see cref="RsaCrtPrivateKey" />; a key whose private parameters cannot be exported
/// cannot sign them.
/// </summary>
/// <param name="key">The RSA private key.</param>
/// <param name="certifiedAsPss"><see langword="true" /> when the certificate names the key <c>id-RSASSA-PSS</c> rather than <c>rsaEncryption</c>.</param>
/// <param name="restriction">What an <c>id-RSASSA-PSS</c> key's own parameters hold its signatures to, or <see langword="null" /> for a key without parameters.</param>
public sealed class RsaTlsSigningKey(RSA key, bool certifiedAsPss = false, RsaPssKeyRestriction? restriction = null) : TlsSigningKey
{
    private bool? privateParametersExportable;

    private protected override bool Fits(TlsSignatureRule rule) =>
        rule.KeyOid == (certifiedAsPss ? TlsSignatureScheme.RsaSsaPssOid : TlsSignatureScheme.RsaEncryptionOid)
        && MaySignWith(rule.Hash)
        && (!IsHandBuilt(rule) || CanExportPrivateParameters());

    private bool MaySignWith(HashAlgorithmName hash) => restriction is null || restriction.Hash == hash;

    // TLS signs RSA-PSS with a salt as long as the hash (RFC 8446 section 4.2.3).
    internal override bool RequiresLongerSaltThan(TlsSignatureRule rule) =>
        restriction is not null && restriction.MinimumSaltLength > SaltLengthOf(rule);

    private static int SaltLengthOf(TlsSignatureRule rule) => CryptographicOperations.HashData(rule.Hash, []).Length;

    private protected override byte[] Sign(TlsSignatureRule rule, byte[] content) =>
        IsHandBuilt(rule) ? SignHandBuilt(rule, content)
        : key.SignData(content, rule.Hash, rule.Kind == TlsSignatureKind.RsaPkcs1 ? RSASignaturePadding.Pkcs1 : RSASignaturePadding.Pss);

    private static void ZeroPrivateParameters(RSAParameters parameters)
    {
        CryptographicOperations.ZeroMemory(parameters.D);
        CryptographicOperations.ZeroMemory(parameters.P);
        CryptographicOperations.ZeroMemory(parameters.Q);
        CryptographicOperations.ZeroMemory(parameters.DP);
        CryptographicOperations.ZeroMemory(parameters.DQ);
        CryptographicOperations.ZeroMemory(parameters.InverseQ);
    }

    /// <summary>Returns, once and then from memory, whether the key's private parameters can be exported.</summary>
    private bool CanExportPrivateParameters()
    {
        privateParametersExportable ??= TryExportPrivateParameters();
        return privateParametersExportable.Value;
    }

    private bool TryExportPrivateParameters()
    {
        try
        {
            ZeroPrivateParameters(key.ExportParameters(includePrivateParameters: true));
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private bool IsHandBuilt(TlsSignatureRule rule) =>
        rule.Kind is TlsSignatureKind.RsaMd5Sha1 or TlsSignatureKind.RsaPkcs1Sha224 || NamesAnotherMaskHashThan(rule);

    // Only a key certified as RSASSA-PSS has a restriction, and it fits only the rsa_pss_pss_* rules.
    private bool NamesAnotherMaskHashThan(TlsSignatureRule rule) => restriction is not null && restriction.MaskHash != rule.Hash;

    /// <summary>
    /// Signs what the BCL cannot make with the raw private operation: RSA-PSS with MGF1 over the hash the key names, or a
    /// PKCS #1 type 1 block, RFC 2246 section 7.4.3's over MD5(content) || SHA-1(content) or
    /// <c>rsa_pkcs1_sha224</c>'s over SHA-224's DigestInfo.
    /// </summary>
    private byte[] SignHandBuilt(TlsSignatureRule rule, byte[] content)
    {
        RSAParameters parameters = key.ExportParameters(includePrivateParameters: true);
        try
        {
            using RsaCrtPrivateKey privateKey = new(parameters);
            byte[] signature = new byte[privateKey.ModulusLength];
            if (rule.Kind == TlsSignatureKind.RsaPss)
            {
                RsaPssSigning.Sign(privateKey, content, rule.Hash, restriction!.MaskHash, SaltLengthOf(rule), signature);
            }
            else
            {
                privateKey.ApplyPrivateExponent(TlsSignatureScheme.BuildHandBuiltPkcs1Block(rule.Kind, content, privateKey.ModulusLength), signature);
            }

            return signature;
        }
        finally
        {
            ZeroPrivateParameters(parameters);
        }
    }
}

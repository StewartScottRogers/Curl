using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// The server's signature on a CertificateVerify or ServerKeyExchange that did not verify, with what OpenSSL words it by: the kind
/// of key, and for an RSA key what the signature decrypts to (BL-7431).
/// </summary>
/// <param name="Key">The public key of the server's certificate.</param>
/// <param name="PssHash">The hash of an RSASSA-PSS signature, whose salt is as long, or <see langword="null" /> for any other signature.</param>
/// <param name="Signature">The signature.</param>
public sealed record TlsRefusedSignature(TlsCertificatePublicKey Key, HashAlgorithmName? PssHash, byte[] Signature)
{
    /// <summary>Gives the refused signature behind the alert a signature check ended with.</summary>
    /// <param name="alert">What <see cref="TlsCertificatePublicKey.VerifySignature(ushort, byte[], byte[])" /> gave.</param>
    /// <param name="key">The key that checked the signature.</param>
    /// <param name="rule">The rule it was checked by.</param>
    /// <param name="signature">The signature.</param>
    /// <returns>The refused signature, or <see langword="null" /> when the signature verified or was never checked.</returns>
    internal static TlsRefusedSignature? Behind(TlsAlertDescription? alert, TlsCertificatePublicKey key, TlsSignatureRule? rule, byte[] signature) =>
        alert == TlsAlertDescription.DecryptError ? new TlsRefusedSignature(key, rule!.Kind == TlsSignatureKind.RsaPss ? rule.Hash : null, signature) : null;
}

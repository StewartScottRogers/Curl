namespace Curl.Tls;

/// <summary>
/// A key that signs with the last byte of every signature flipped, so that the server refuses it: what curl's OpenSSL build does
/// with a private key whose private exponent and CRT parts are all wrong, which it loads and finds bad only when the server
/// verifies the signature (BL-7378, measured with curl 8.24.0 and OpenSSL 3.5.10).
/// </summary>
/// <param name="key">The key whose schemes and signatures are used.</param>
public sealed class SpoiledSignatureTlsSigningKey(TlsSigningKey key) : TlsSigningKey
{
    private protected override bool Fits(TlsSignatureRule rule) => key.CanSign(rule);

    private protected override byte[] Sign(TlsSignatureRule rule, byte[] content)
    {
        var signature = key.SignByRule(rule, content);
        signature[^1] ^= 1;
        return signature;
    }
}

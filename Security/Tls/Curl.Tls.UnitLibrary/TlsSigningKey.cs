namespace Curl.Tls;

/// <summary>
/// A private key that signs a CertificateVerify (TLS 1.3, or TLS 1.2 and below): the
/// client certificate's key, or in tests the in-memory server's.
/// </summary>
public abstract class TlsSigningKey
{
    /// <summary>Returns whether this key can sign a TLS 1.3 CertificateVerify with <paramref name="scheme" />.</summary>
    /// <param name="scheme">The signature scheme code point.</param>
    /// <returns><see langword="true" /> when the scheme fits the key's type, curve and padding.</returns>
    public bool CanSign(ushort scheme) => CanSign(TlsSignatureScheme.FindRule(scheme));

    /// <summary>Signs <paramref name="content" /> with the TLS 1.3 scheme <paramref name="scheme" />.</summary>
    /// <param name="scheme">A scheme <see cref="CanSign(ushort)" /> accepts.</param>
    /// <param name="content">The content to sign.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ArgumentException">The key cannot sign with the scheme.</exception>
    public byte[] Sign(ushort scheme, byte[] content)
    {
        TlsSignatureRule? rule = TlsSignatureScheme.FindRule(scheme);
        return CanSign(rule)
            ? Sign(rule!, content)
            : throw new ArgumentException($"This key cannot sign with signature scheme 0x{scheme:x4}.", nameof(scheme));
    }

    /// <summary>
    /// Returns whether this key can sign a TLS 1.3 CertificateVerify with <paramref name="scheme" /> and the salt TLS signs
    /// RSA-PSS with, which <see cref="CanSign(ushort)" /> leaves out, as OpenSSL finds that out only when it signs.
    /// </summary>
    /// <param name="scheme">The signature scheme code point.</param>
    /// <returns><see langword="true" /> when the scheme fits the key.</returns>
    public bool CanSignTls13(ushort scheme) => CanSignWithTlsSalt(TlsSignatureScheme.FindRule(scheme));

    /// <summary>Returns whether this key can sign a TLS 1.2 CertificateVerify with <paramref name="scheme" />, with the salt TLS signs RSA-PSS with.</summary>
    /// <param name="scheme">The signature scheme code point.</param>
    /// <returns><see langword="true" /> when the scheme fits the key.</returns>
    public bool CanSignTls12(ushort scheme) => CanSignWithTlsSalt(TlsSignatureScheme.FindTls12Rule(scheme));

    /// <summary>Signs <paramref name="content" /> with the TLS 1.2 scheme <paramref name="scheme" />.</summary>
    /// <param name="scheme">A scheme <see cref="CanSignTls12" /> accepts.</param>
    /// <param name="content">The content to sign: every handshake message so far.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ArgumentException">The key cannot sign with the scheme.</exception>
    public byte[] SignTls12(ushort scheme, byte[] content) =>
        CanSignTls12(scheme)
            ? Sign(TlsSignatureScheme.FindTls12Rule(scheme)!, content)
            : throw new ArgumentException($"This key cannot sign with TLS 1.2 signature scheme 0x{scheme:x4}.", nameof(scheme));

    /// <summary>Returns whether this key can sign by <paramref name="rule" />; a missing rule signs nothing.</summary>
    internal bool CanSign(TlsSignatureRule? rule) => rule is not null && Fits(rule);

    /// <summary>Signs <paramref name="content" /> by <paramref name="rule" />, which <see cref="CanSign(TlsSignatureRule)" /> accepted.</summary>
    internal byte[] SignByRule(TlsSignatureRule rule, byte[] content) => Sign(rule, content);

    /// <summary>
    /// Returns whether the key asks for a longer salt than the one TLS signs with by <paramref name="rule" />, which
    /// <see cref="CanSign(TlsSignatureRule)" /> accepted. OpenSSL chooses the scheme all the same and then fails to sign, which
    /// ends the handshake.
    /// </summary>
    internal virtual bool RequiresLongerSaltThan(TlsSignatureRule rule) => false;

    private bool CanSignWithTlsSalt(TlsSignatureRule? rule) => rule is not null && Fits(rule) && !RequiresLongerSaltThan(rule);

    private protected abstract bool Fits(TlsSignatureRule rule);

    private protected abstract byte[] Sign(TlsSignatureRule rule, byte[] content);
}

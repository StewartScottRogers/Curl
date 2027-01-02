namespace Curl.Tls;

/// <summary>
/// A key held outside this library, whose owner signs TLS 1.3 CertificateVerify messages for it: the client certificate a
/// transfer's TLS provider gives a handler that runs its own QUIC handshake (ADR-2057). It signs with no TLS 1.2 scheme that
/// TLS 1.3 lacks.
/// </summary>
/// <param name="canSign">Tells whether the owner signs with a signature scheme, by its code point.</param>
/// <param name="sign">Signs content with a scheme <paramref name="canSign" /> accepts.</param>
public sealed class RelayedTlsSigningKey(Func<ushort, bool> canSign, Func<ushort, byte[], byte[]> sign) : TlsSigningKey
{
    private protected override bool Fits(TlsSignatureRule rule) =>
        TlsSignatureScheme.FindScheme(rule) is { } scheme && canSign(scheme);

    private protected override byte[] Sign(TlsSignatureRule rule, byte[] content) => sign(TlsSignatureScheme.FindScheme(rule)!.Value, content);
}

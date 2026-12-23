namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Puts the certificate chain of a handshake an extension runs itself - QUIC for WebTransport and DNS over QUIC, DTLS
/// for <c>coaps://</c> - through curl's verification and then through the activated certificate checks (ADR-1695).
/// <see cref="ITlsProvider.VerifyServerCertificateChain" /> is synchronous and knows no port, so under a check it refuses
/// every chain; such a handshake calls <see cref="VerifyChainBeforeChecks" /> while it runs and
/// <see cref="RefusalOfChecksAsync" /> before it sends anything of the transfer's.
/// </summary>
public static class HandshakeCertificateChecks
{
    /// <summary>Judges a chain with curl's trust settings alone; the caller must ask <see cref="RefusalOfChecksAsync" /> before it sends application data.</summary>
    /// <param name="tlsProvider">The TLS provider the engine gave the handler.</param>
    /// <param name="certificates">The DER certificates in the order the server sent them, its own first.</param>
    /// <param name="targetHost">The host name the certificate is checked against.</param>
    /// <returns>curl's verdict.</returns>
    public static ServerCertificateChainVerdict VerifyChainBeforeChecks(this ITlsProvider tlsProvider, IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        tlsProvider is CertificateCheckingTlsProvider checking
            ? checking.CurlVerdictOn(certificates, targetHost)
            : tlsProvider.VerifyServerCertificateChain(certificates, targetHost);

    /// <summary>Runs every activated check on a chain curl accepted.</summary>
    /// <param name="tlsProvider">The TLS provider the engine gave the handler.</param>
    /// <param name="certificates">The DER certificates the server sent, its own first; empty when it sent none, which a check judges too.</param>
    /// <param name="targetHost">The host name the chain was verified against.</param>
    /// <param name="port">The server's port.</param>
    /// <param name="transport">The transport protocol the service is named by.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The first refusal, which ends the transfer with exit 60, or <see langword="null" /> when every check let the chain stand or none is active.</returns>
    public static ValueTask<string?> RefusalOfChecksAsync(this ITlsProvider tlsProvider, IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost, int port, ServerTransport transport, CancellationToken cancellationToken) =>
        tlsProvider is CertificateCheckingTlsProvider checking
            ? checking.FirstRefusalAsync(certificates, targetHost, port, transport, cancellationToken)
            : ValueTask.FromResult<string?>(null);
}

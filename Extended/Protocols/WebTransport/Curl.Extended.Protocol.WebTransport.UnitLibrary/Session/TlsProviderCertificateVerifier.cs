using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>
/// Hands the chain a WebTransport server presents in the QUIC handshake to
/// <see cref="HandshakeCertificateChecks.VerifyChainBeforeChecks" />, so it is judged as curl's own TLS judges one.
/// </summary>
/// <param name="tlsProvider">Judges the chain.</param>
/// <param name="targetHost">The name the server's certificate is checked against.</param>
internal sealed class TlsProviderCertificateVerifier(ITlsProvider tlsProvider, string targetHost) : IServerCertificateVerifier
{
    private IReadOnlyList<ReadOnlyMemory<byte>> presentedChain = [];

    /// <inheritdoc />
    public ServerCertificateVerdict Verify(ServerCertificateChain presented)
    {
        ArgumentNullException.ThrowIfNull(presented);
        presentedChain = [.. presented.Certificates.Select(certificate => (ReadOnlyMemory<byte>)certificate)];
        ServerCertificateChainVerdict verdict = tlsProvider.VerifyChainBeforeChecks(presentedChain, targetHost);
        return verdict.IsAccepted ? ServerCertificateVerdict.Accepted : ServerCertificateVerdict.Rejected((verdict.ExitCode, verdict.ErrorMessage!));
    }

    /// <summary>
    /// Runs the option group's certificate checks (<c>--mldsa-verify</c>, <c>--require-sct</c>, <c>--dane</c>) on the chain
    /// <see cref="Verify" /> was given, or on an empty one when the handshake presented none. The caller asks once the
    /// handshake completed and sends nothing before the answer (ADR-1695).
    /// </summary>
    /// <param name="port">The server's port.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The message the connection is refused with, exit 60, or <see langword="null" /> to let it stand.</returns>
    public ValueTask<string?> RefusalOfChecksAsync(int port, CancellationToken cancellationToken) =>
        tlsProvider.RefusalOfChecksAsync(presentedChain, targetHost, port, ServerTransport.Tcp, cancellationToken);
}

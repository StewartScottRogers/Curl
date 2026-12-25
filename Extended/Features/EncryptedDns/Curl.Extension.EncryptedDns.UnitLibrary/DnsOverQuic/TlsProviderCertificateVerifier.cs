using Curl.Extension.Abstractions.Certificates;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// Hands the chain a DNS-over-QUIC server presents to <see cref="HandshakeCertificateChecks.VerifyChainBeforeChecks" />
/// (ADR-1052), so the QUIC handshake judges it as curl's own TLS judges a certificate.
/// </summary>
/// <param name="tlsProvider">Judges the chain.</param>
/// <param name="targetHost">The name the server's certificate is checked against.</param>
internal sealed class TlsProviderCertificateVerifier(ITlsProvider tlsProvider, string targetHost) : IServerCertificateVerifier
{
    private IReadOnlyList<ReadOnlyMemory<byte>> presentedChain = [];

    /// <summary>Gets the lookup failure that names the server's certificate once <see cref="Verify" /> refused it, else <see cref="DnsLookupFailure.None" />.</summary>
    public DnsLookupFailure LookupFailure { get; private set; }

    /// <inheritdoc />
    public ServerCertificateVerdict Verify(ServerCertificateChain presented)
    {
        ArgumentNullException.ThrowIfNull(presented);
        presentedChain = [.. presented.Certificates.Select(certificate => (ReadOnlyMemory<byte>)certificate)];
        ServerCertificateChainVerdict verdict = tlsProvider.VerifyChainBeforeChecks(presentedChain, targetHost);
        if (verdict.IsAccepted)
        {
            return ServerCertificateVerdict.Accepted;
        }

        LookupFailure = DnsLookupFailure.DnsOverQuicCertificateNotTrusted;
        return ServerCertificateVerdict.Rejected((verdict.ExitCode, verdict.ErrorMessage!));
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
        tlsProvider.RefusalOfChecksAsync(presentedChain, targetHost, port, ServerTransport.Udp, cancellationToken);
}

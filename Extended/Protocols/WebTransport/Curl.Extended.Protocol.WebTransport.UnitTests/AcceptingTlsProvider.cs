using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>A TLS provider that only judges chains, and accepts every one as <c>-k</c> does, and gives the terms of a QUIC handshake.</summary>
internal sealed class AcceptingTlsProvider : ITlsProvider
{
    /// <summary>Gets what the TLS options leave a QUIC handshake: OpenSSL's suites and no certificate, unless a test says otherwise.</summary>
    public Func<OwnHandshakeTerms> QuicTerms { get; init; } = () => OwnHandshakeTerms.Allowed([0x1302, 0x1303, 0x1301], _ => null);

    public OwnHandshakeTerms TermsOfOwnQuicHandshake() => QuicTerms();

    public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        ServerCertificateChainVerdict.Accepted;
}

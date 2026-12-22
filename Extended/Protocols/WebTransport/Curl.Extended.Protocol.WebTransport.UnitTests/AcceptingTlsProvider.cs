using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>A TLS provider that only judges chains, and accepts every one as <c>-k</c> does.</summary>
internal sealed class AcceptingTlsProvider : ITlsProvider
{
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        ServerCertificateChainVerdict.Accepted;
}

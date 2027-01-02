using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The TLS provider a host hands an extension's connection hook, which runs curl's handshakes itself over a connection it
/// opened (ADR-1055): the origin's provider, whose <see cref="TrustedFor" /> gives an HTTPS forward proxy's handshake to the
/// provider built from the <c>--proxy-*</c> TLS options, as <see cref="TcpConnector" /> does on curl's own connections. So
/// <c>-k</c> and <c>--cacert</c>, which name trust for the origin, never decide about the proxy (ADR-1827).
/// </summary>
/// <param name="origin">The provider built from the origin's TLS options.</param>
/// <param name="proxy">The provider built from the <c>--proxy-*</c> TLS options.</param>
public sealed class ForwardProxyAwareTlsProvider(ITlsProvider origin, ITlsProvider proxy) : ITlsProvider
{
    /// <summary>Gives the provider for the target's handshake: the proxy's for a forward proxy, otherwise the origin's.</summary>
    /// <param name="target">The target whose handshake is about to run.</param>
    /// <returns>The provider, with the trust the target asks for.</returns>
    public ITlsProvider TrustedFor(ConnectTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsForwardProxy)
        {
            return origin.TrustedFor(target);
        }

        ITlsProvider trusted = proxy.TrustedFor(target);
        return trusted is IHandshakeReportingTlsProvider reporting ? new ProxyHandshakeTlsProvider(reporting) : trusted;
    }

    /// <inheritdoc />
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
        origin.AuthenticateAsClientAsync(plaintext, targetHost, cancellationToken);

    /// <inheritdoc />
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
        origin.AuthenticateAsClientAsync(plaintext, targetHost, events, cancellationToken);

    /// <inheritdoc />
    public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken) =>
        origin.AuthenticateAsClientAsync(plaintext, targetHost, events, applicationProtocols, cancellationToken);

    /// <inheritdoc />
    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        origin.VerifyServerCertificateChain(certificates, targetHost);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites) =>
        origin.TermsOfOwnTls12Handshake(runnableCipherSuites);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnQuicHandshake() => origin.TermsOfOwnQuicHandshake();

    /// <summary>Runs every handshake as one with an HTTPS proxy, so <c>-v</c> names the proxy's certificate as such.</summary>
    /// <param name="proxy">The proxy's provider.</param>
    private sealed class ProxyHandshakeTlsProvider(IHandshakeReportingTlsProvider proxy) : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            AuthenticateAsClientAsync(plaintext, targetHost, NoTransferEvents.Instance, cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
            AuthenticateAsClientAsync(plaintext, targetHost, events, [], cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken) =>
            proxy.AuthenticateAsClientAsync(plaintext, targetHost, events, isProxy: true, applicationProtocols, cancellationToken);

        public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
            proxy.VerifyServerCertificateChain(certificates, targetHost);

        /// <inheritdoc />
        public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites) =>
            proxy.TermsOfOwnTls12Handshake(runnableCipherSuites);

        /// <inheritdoc />
        public OwnHandshakeTerms TermsOfOwnQuicHandshake() => proxy.TermsOfOwnQuicHandshake();
    }
}

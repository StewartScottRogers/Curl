namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Opens connections through curl's connector and puts the chain of each TLS connection it opened through
/// the activated certificate checks (ADR-1016), a QUIC connection's included. A check is asked about each of them even
/// when the connect reported no certificate, as a resumed TLS session's does not, so none passes unchecked (ADR-1682). Each connection it opened keeps its target's port, so an in-place
/// upgrade of it later is checked with that port (ADR-1141). A reused connection an earlier transfer upgraded in place
/// is judged on that upgrade's chain, and replaced by a new connection when a check refuses it (ADR-1715).
/// A host left unresolved because a check refused the DNS resolver's own server names that check's option (ADR-1703).
/// </summary>
/// <param name="inner">curl's connector.</param>
/// <param name="hooks">The activated checks.</param>
internal sealed class CertificateCheckingConnector(IConnector inner, CertificateCheckHooks hooks) : IConnector
{
    /// <inheritdoc />
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ConnectResult result = await NamingRefusalAsync(() => inner.ConnectAsync(target, cancellationToken)).ConfigureAwait(false);
        while (await hooks.ClosesRefusedUpgradeAsync(result, target, cancellationToken).ConfigureAwait(false))
        {
            // The closed connection has left the pool, so this ends at the latest with a new connection, which its own upgrade checks.
            result = await NamingRefusalAsync(() => inner.ConnectAsync(target, cancellationToken)).ConfigureAwait(false);
        }

        return await hooks.CheckedConnectAsync(result, target, handshook: target.UseTls, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        await hooks.CheckedMultiplexedConnectAsync(
            await ResolverCertificateRefusal.NamedInFailureOfAsync(
                () => inner.ConnectMultiplexedAsync(target, cancellationToken),
                result => (result.ExitCode, result.ErrorMessage),
                (result, message) => MultiplexedConnectResult.Failed(result.ExitCode, message)).ConfigureAwait(false),
            target,
            cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        inner.OpenUdpTunnelAsync(target, cancellationToken);

    /// <inheritdoc />
    public async ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
        await hooks.CheckedConnectAsync(await NamingRefusalAsync(() => inner.ConnectMultiplexedSessionAsync(target, openSession, cancellationToken)).ConfigureAwait(false), target, handshook: true, cancellationToken).ConfigureAwait(false);

    private static ValueTask<ConnectResult> NamingRefusalAsync(Func<ValueTask<ConnectResult>> connect) =>
        ResolverCertificateRefusal.NamedInFailureOfAsync(connect, result => (result.ExitCode, result.ErrorMessage), (result, message) => result.WithErrorMessage(message));
}

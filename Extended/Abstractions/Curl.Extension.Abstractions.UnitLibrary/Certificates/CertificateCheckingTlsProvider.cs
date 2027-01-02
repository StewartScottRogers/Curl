namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Upgrades connections through curl's TLS provider and puts the chain of each handshake it accepted through
/// the activated certificate checks (ADR-1016): SMTP, IMAP and POP3 STARTTLS and FTP <c>AUTH TLS</c>. A check is given
/// the port the checking connector opened the plaintext connection to, or none when it did not open it (ADR-1141).
/// </summary>
/// <param name="inner">curl's TLS provider.</param>
/// <param name="hooks">The activated checks.</param>
internal sealed class CertificateCheckingTlsProvider(ITlsProvider inner, CertificateCheckHooks hooks) : ITlsProvider
{
    /// <inheritdoc />
    public ITlsProvider TrustedFor(ConnectTarget target) => new CertificateCheckingTlsProvider(inner.TrustedFor(target), hooks);

    /// <inheritdoc />
    public async ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
        await hooks.CheckedAsync(await inner.AuthenticateAsClientAsync(plaintext, targetHost, cancellationToken).ConfigureAwait(false), targetHost, hooks.PortOf(plaintext), handshook: true, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
        await hooks.CheckedAsync(await inner.AuthenticateAsClientAsync(plaintext, targetHost, events, cancellationToken).ConfigureAwait(false), targetHost, hooks.PortOf(plaintext), handshook: true, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken) =>
        await hooks.CheckedAsync(await inner.AuthenticateAsClientAsync(plaintext, targetHost, events, applicationProtocols, cancellationToken).ConfigureAwait(false), targetHost, hooks.PortOf(plaintext), handshook: true, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Secures an FTPS connection and checks it with the port of its control connection (ADR-1690): the server's TLSA
    /// records name the port the service listens on, not the passive or active port one transfer used. The port goes from
    /// <paramref name="sessionSource" /> to <paramref name="plaintext" /> and on to the secured connection, so a control
    /// connection keeps its port through <c>AUTH TLS</c>. A session source whose port is unknown passes none on, and
    /// the check decides what an unknown port means (ADR-1141).
    /// </summary>
    /// <param name="plaintext">The connection to secure.</param>
    /// <param name="sessionSource">The connection whose session to resume: the control connection, which names itself.</param>
    /// <param name="targetHost">The host name to validate the server certificate against.</param>
    /// <param name="events">Where the handshake is reported.</param>
    /// <param name="cancellationToken">Cancels the handshake and the checks.</param>
    /// <returns>The secured connection, or exit 60 with the refusal of curl or of a check.</returns>
    public async ValueTask<ConnectResult> AuthenticateAsClientResumingSessionOfAsync(IConnection plaintext, IConnection sessionSource, string targetHost, ITransferEvents events, CancellationToken cancellationToken)
    {
        hooks.PassPortOn(sessionSource, plaintext);
        ConnectResult secured = await inner.AuthenticateAsClientResumingSessionOfAsync(plaintext, sessionSource, targetHost, events, cancellationToken).ConfigureAwait(false);
        ConnectResult result = await hooks.CheckedAsync(secured, targetHost, hooks.PortOf(plaintext), handshook: true, cancellationToken).ConfigureAwait(false);
        if (result.Connection is { } connection)
        {
            hooks.PassPortOn(plaintext, connection);
        }

        return result;
    }

    /// <summary>
    /// Gives curl's refusal of a chain, and refuses one curl accepts: a check may be asynchronous and needs the server's
    /// port, neither of which this method has, so a handshake that asks nothing else never passes unchecked. One that runs
    /// the checks asks <see cref="HandshakeCertificateChecks" /> instead (ADR-1695).
    /// </summary>
    /// <param name="certificates">The DER certificates in the order the server sent them, its own first.</param>
    /// <param name="targetHost">The host name the certificate is checked against.</param>
    /// <returns>A rejection, always: curl's, or exit 60 naming the options whose checks cannot run.</returns>
    public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost)
    {
        ServerCertificateChainVerdict verdict = CurlVerdictOn(certificates, targetHost);
        return verdict.IsAccepted
            ? ServerCertificateChainVerdict.Rejected(CurlExitCode.PeerFailedVerification, $"{hooks.OptionNames} cannot check the server certificate of this connection")
            : verdict;
    }

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites) => inner.TermsOfOwnTls12Handshake(runnableCipherSuites);

    /// <inheritdoc />
    public OwnHandshakeTerms TermsOfOwnQuicHandshake() => inner.TermsOfOwnQuicHandshake();

    /// <summary>Gives curl's own verdict on a chain, which the checks have not seen.</summary>
    /// <param name="certificates">The DER certificates in the order the server sent them, its own first.</param>
    /// <param name="targetHost">The host name the certificate is checked against.</param>
    /// <returns>curl's verdict.</returns>
    internal ServerCertificateChainVerdict CurlVerdictOn(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) =>
        inner.VerifyServerCertificateChain(certificates, targetHost);

    /// <summary>Runs the checks on a chain curl accepted until one refuses.</summary>
    /// <param name="certificates">The DER certificates the server sent, its own first.</param>
    /// <param name="targetHost">The host name the chain was verified against.</param>
    /// <param name="port">The server's port.</param>
    /// <param name="transport">The transport protocol the service is named by.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The first refusal, or <see langword="null" />.</returns>
    internal ValueTask<string?> FirstRefusalAsync(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost, int port, ServerTransport transport, CancellationToken cancellationToken) =>
        hooks.FirstRefusalAsync(certificates, targetHost, port, transport, cancellationToken);
}

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// One QUIC handshake a protocol handler runs itself, held to what the transfer's TLS options leave it (ADR-2057): it offers the
/// cipher suites and groups of the terms and presents their client certificate to a server that asks for one. Under <c>--cert-status</c> it asks the server to staple an OCSP
/// response and fails unless the terms accept it (ADR-2061).
/// </summary>
/// <param name="terms">The terms, not refused, which the caller keeps until the handshake is over.</param>
/// <param name="targetHost">The host name the server's certificate is checked against.</param>
public sealed class QuicHandshakeUnderTerms(OwnHandshakeTerms terms, string targetHost)
{
    /// <summary>The message of the failure when the client certificate fits none of the signature schemes the server accepts.</summary>
    public const string ClientCertificateUnfit = "QUIC handshake failed: the client certificate cannot sign with any signature algorithm the server accepts";

    private bool hasClientCertificateForServer;

    /// <summary>Gives the settings the handshake runs with.</summary>
    /// <param name="settings">The handler's own settings.</param>
    /// <returns>The settings with the cipher suites, the groups and the client certificate of the terms, asking for the stapled OCSP response when they judge one.</returns>
    public QuicClientSettings SettingsFrom(QuicClientSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings with
        {
            Tls = AskingForTheStatus(settings.Tls) with
            {
                CipherSuites = terms.CipherSuites,
                SupportedGroups = terms.Groups?.Supported ?? settings.Tls.SupportedGroups,
                KeyShareGroups = terms.Groups?.KeyShares ?? settings.Tls.KeyShareGroups,
                ClientCertificateChooser = ChooseClientCertificate,
            },
        };
    }

    /// <summary>Runs the handshake.</summary>
    /// <param name="state">The connection, made with <see cref="SettingsFrom" />'s settings.</param>
    /// <param name="channel">The channel to the server.</param>
    /// <param name="timeProvider">Times the handshake.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>
    /// <see langword="null" /> once the handshake is over, or its failure: exit 58 when the server asked for a client certificate
    /// and the one given fits none of its signature schemes, as going on without it would drop <c>--cert</c> without a word, and exit 91
    /// when the terms refuse the stapled OCSP response or its absence. The caller sends nothing on a connection that failed.
    /// </returns>
    public async ValueTask<QuicHandshakeFailure?> RunAsync(QuicClientConnectionState state, IDatagramChannel channel, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        return await new QuicClientConnector(timeProvider).RunHandshakeAsync(state, channel, null, cancellationToken).ConfigureAwait(false)
            ?? UnfitClientCertificate(state.Tls)
            ?? RefusedStatus(state.Tls);
    }

    private QuicHandshakeFailure? UnfitClientCertificate(Tls13ClientHandshake tls) =>
        hasClientCertificateForServer && !tls.ClientCertificateSent ? new QuicHandshakeFailure(CurlExitCode.SslCertProblem, ClientCertificateUnfit) : null;

    private QuicHandshakeFailure? RefusedStatus(Tls13ClientHandshake tls) =>
        terms.RefusalOfStapledStatus?.Invoke(tls.ServerCertificates, targetHost, tls.OcspResponse) is { } refusal
            ? new QuicHandshakeFailure(CurlExitCode.SslInvalidCertStatus, refusal)
            : null;

    // status_request goes right after supported_groups, as OpenSSL sends it (ADR-1795). The terms judge the response once the
    // handshake is over, so the handshake lets any through.
    private Tls13ClientSettings AskingForTheStatus(Tls13ClientSettings tls) =>
        terms.RefusalOfStapledStatus is null
            ? tls
            : tls with
            {
                RequestOcspStatus = true,
                DefersCertificateStatusRejection = true,
                ExtensionOrder = [.. tls.ExtensionOrder.SelectMany(static type => type == TlsExtensionType.SupportedGroups ? [type, TlsExtensionType.StatusRequest] : new[] { type })],
            };

    private TlsClientCertificate? ChooseClientCertificate(IReadOnlyList<byte[]> certificateAuthorities)
    {
        var certificate = terms.ClientCertificateFor(certificateAuthorities);
        hasClientCertificateForServer = certificate is not null;
        return certificate is null ? null : new TlsClientCertificate(certificate.CertificateChain, new RelayedTlsSigningKey(certificate.CanSign, certificate.Sign));
    }
}

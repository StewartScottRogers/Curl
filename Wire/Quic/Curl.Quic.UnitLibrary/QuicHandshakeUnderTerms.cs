using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// One QUIC handshake a protocol handler runs itself, held to what the transfer's TLS options leave it (ADR-2057): it offers the
/// cipher suites and groups of the terms and presents their client certificate to a server that asks for one.
/// </summary>
/// <param name="terms">The terms, not refused, which the caller keeps until the handshake is over.</param>
public sealed class QuicHandshakeUnderTerms(OwnHandshakeTerms terms)
{
    /// <summary>The message of the failure when the client certificate fits none of the signature schemes the server accepts.</summary>
    public const string ClientCertificateUnfit = "QUIC handshake failed: the client certificate cannot sign with any signature algorithm the server accepts";

    private bool hasClientCertificateForServer;

    /// <summary>Gives the settings the handshake runs with.</summary>
    /// <param name="settings">The handler's own settings.</param>
    /// <returns>The settings with the cipher suites, the groups and the client certificate of the terms.</returns>
    public QuicClientSettings SettingsFrom(QuicClientSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings with
        {
            Tls = settings.Tls with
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
    /// and the one given fits none of its signature schemes, as going on without it would drop <c>--cert</c> without a word.
    /// </returns>
    public async ValueTask<QuicHandshakeFailure?> RunAsync(QuicClientConnectionState state, IDatagramChannel channel, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        return await new QuicClientConnector(timeProvider).RunHandshakeAsync(state, channel, null, cancellationToken).ConfigureAwait(false)
            ?? (hasClientCertificateForServer && !state.Tls.ClientCertificateSent ? new QuicHandshakeFailure(CurlExitCode.SslCertProblem, ClientCertificateUnfit) : null);
    }

    private TlsClientCertificate? ChooseClientCertificate(IReadOnlyList<byte[]> certificateAuthorities)
    {
        var certificate = terms.ClientCertificateFor(certificateAuthorities);
        hasClientCertificateForServer = certificate is not null;
        return certificate is null ? null : new TlsClientCertificate(certificate.CertificateChain, new RelayedTlsSigningKey(certificate.CanSign, certificate.Sign));
    }
}

using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>
/// Dials the QUIC connection a WebTransport session runs on (ADR-1089): ALPN <c>h3</c> and a non-zero
/// <c>max_datagram_frame_size</c> (draft-ietf-webtrans-http3-16 section 3.1, RFC 9221 section 3), with
/// curl's other transport parameters. The handshake keeps to the transfer's TLS options: their cipher suites, their client
/// certificate, the stapled OCSP response <c>--cert-status</c> requires (ADR-2061), and no handshake at all when they rule TLS 1.3 out (ADR-2057).
/// </summary>
/// <param name="connector">Opens the UDP channel, resolving the host as curl does.</param>
/// <param name="tlsProvider">Judges the server's certificate chain and says what the TLS options leave the handshake.</param>
/// <param name="timeProvider">Times the handshake and the connection.</param>
internal sealed class WebTransportQuicDialer(IDatagramConnector connector, ITlsProvider tlsProvider, TimeProvider timeProvider)
{
    /// <summary>The largest DATAGRAM frame the client accepts, advertised in <c>max_datagram_frame_size</c>.</summary>
    public const ulong MaxDatagramFrameSize = 65535;

    /// <summary>Gets the QUIC settings for <paramref name="serverName" />.</summary>
    /// <param name="serverName">The host the certificate must name.</param>
    /// <returns>The settings.</returns>
    public static QuicClientSettings CreateQuicSettings(string serverName) => new()
    {
        Tls = QuicClientSettings.CreateOpenSslTlsSettings(serverName) with { ApplicationProtocols = ["h3"] },
        TransportParameters = QuicTransportParameters.CurlClientDefaults with { MaxDatagramFrameSize = MaxDatagramFrameSize },
    };

    /// <summary>Opens the channel and runs the QUIC handshake, reporting nothing.</summary>
    /// <param name="request">The host and port to dial.</param>
    /// <param name="cancellationToken">Cancels the dial.</param>
    /// <returns>The connection, past its handshake.</returns>
    /// <exception cref="WebTransportException">The channel did not open or the handshake failed, with curl's exit code for it.</exception>
    public ValueTask<IMultiplexedConnection> DialAsync(WebTransportRequest request, CancellationToken cancellationToken) =>
        DialAsync(request, NoTransferEvents.Instance, cancellationToken);

    /// <summary>
    /// Opens the channel and runs the QUIC handshake, then reports the TLS handshake and the opened connection
    /// to <paramref name="events" />, which <c>-v</c> writes as the TLS backend's lines and the
    /// <c>Established connection</c> line (CurlSurface:verbose-webtransport-1).
    /// </summary>
    /// <param name="request">The host and port to dial.</param>
    /// <param name="events">Where the TLS handshake and the opened connection are reported.</param>
    /// <param name="cancellationToken">Cancels the dial.</param>
    /// <returns>The connection, past its handshake.</returns>
    /// <exception cref="WebTransportException">The channel did not open or the handshake failed, with curl's exit code for it.</exception>
    public async ValueTask<IMultiplexedConnection> DialAsync(WebTransportRequest request, ITransferEvents events, CancellationToken cancellationToken)
    {
        (QuicClientConnectionState state, IDatagramChannel channel, TlsProviderCertificateVerifier verifier) = await HandshakeAtAnAddressAsync(request, cancellationToken).ConfigureAwait(false);
        QuicConnection connection = new(state, channel, timeProvider);
        await RefuseUncheckedAsync(connection, verifier, request.Port, cancellationToken).ConfigureAwait(false);
        events.ReportTlsHandshake(new TlsHandshakeEvent
        {
            ProtocolVersion = SslProtocols.Tls13,
            CipherSuite = (System.Net.Security.TlsCipherSuite)state.Tls.CipherSuite!.Code,
            NegotiatedApplicationProtocol = state.Tls.ApplicationProtocol,
            OfferedApplicationProtocols = [],
            ServerCertificate = null,
            CertificateVerified = true,
            IsQuic = true,
        });
        events.ReportConnectionOpened(new ConnectionOpenedEvent
        {
            HostName = request.Host,
            RemoteEndPoint = channel.ServerEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, request.Port),
            LocalEndPoint = channel.LocalEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, 0),
            ConnectionNumber = 1,
        });
        return connection;
    }

    /// <summary>
    /// Puts the server's chain to the option group's certificate checks (ADR-1695), over the connection that keeps
    /// answering the server meanwhile, and disposes it when one refuses the chain or fails.
    /// </summary>
    /// <exception cref="WebTransportException">A check refused the chain: exit 60 with its message.</exception>
    private static async ValueTask RefuseUncheckedAsync(QuicConnection connection, TlsProviderCertificateVerifier verifier, int port, CancellationToken cancellationToken)
    {
        Exception? failure;
        try
        {
            string? refusal = await verifier.RefusalOfChecksAsync(port, cancellationToken).ConfigureAwait(false);
            failure = refusal is null ? null : new WebTransportException(CurlExitCode.PeerFailedVerification, refusal);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        if (failure is not null)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw failure;
        }
    }

    /// <summary>
    /// Opens the channel and runs the QUIC handshake at the host's first address and, when its port answers with an
    /// ICMP port unreachable, at the next resolved address, as every curl connection does and as <c>coap://</c> does
    /// (EXT-197): <c>localhost</c> resolves to <c>::1</c> first, and a server that listens on IPv4 only is at
    /// <c>127.0.0.1</c>. With no address left the first refusal ends the dial. Nothing is opened when the TLS options rule the
    /// handshake out.
    /// </summary>
    private async ValueTask<(QuicClientConnectionState State, IDatagramChannel Channel, TlsProviderCertificateVerifier Verifier)> HandshakeAtAnAddressAsync(WebTransportRequest request, CancellationToken cancellationToken)
    {
        using OwnHandshakeTerms terms = tlsProvider.TermsOfOwnQuicHandshake();
        if (terms.IsRefused)
        {
            throw new WebTransportException(terms.ExitCode, terms.ErrorMessage!);
        }

        DatagramOpenResult open = await connector.OpenAsync(request.Host, request.Port, cancellationToken).ConfigureAwait(false);
        var walk = new DatagramAddressWalk(open.Resolution);
        SocketException? firstRefusal = null;
        while (true)
        {
            try
            {
                return await HandshakeOverOpenedAsync(request, open, walk, terms, cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException refused) when (DatagramAddressWalk.IsPortUnreachable(refused))
            {
                firstRefusal ??= refused;
                open = await OpenNextAddressAsync(request.Port, walk, cancellationToken).ConfigureAwait(false) is { Channel: not null } reopened
                    ? reopened
                    : throw firstRefusal;
            }
        }
    }

    /// <summary>
    /// Opens the channel to the next resolved address that has not refused the handshake, by its address literal (the
    /// connector's resolution already applied <c>-4</c>, <c>-6</c> and <c>--resolve</c>), or gives <see langword="null" />
    /// when none is left.
    /// </summary>
    private async ValueTask<DatagramOpenResult?> OpenNextAddressAsync(int port, DatagramAddressWalk walk, CancellationToken cancellationToken) =>
        walk.Next() is { } next ? await connector.OpenAsync(next.ToString(), port, cancellationToken).ConfigureAwait(false) : null;

    /// <summary>
    /// Runs the handshake over the channel <paramref name="open" /> gives; a refused channel is disposed and recorded in
    /// <paramref name="walk" />, and the refusal rethrown.
    /// </summary>
    private async ValueTask<(QuicClientConnectionState State, IDatagramChannel Channel, TlsProviderCertificateVerifier Verifier)> HandshakeOverOpenedAsync(WebTransportRequest request, DatagramOpenResult open, DatagramAddressWalk walk, OwnHandshakeTerms terms, CancellationToken cancellationToken)
    {
        if (open.Channel is not { } channel)
        {
            throw new WebTransportException(open.ExitCode, open.ErrorMessage!);
        }

        channel.ConnectToServer();
        TlsProviderCertificateVerifier verifier = new(tlsProvider, request.Host);
        QuicHandshakeUnderTerms handshake = new(terms, request.Host);
        QuicClientConnectionState state = new(handshake.SettingsFrom(CreateQuicSettings(request.Host)), SystemTlsRandomSource.Instance, verifier, timeProvider);
        Exception refusal;
        try
        {
            if (await handshake.RunAsync(state, channel, timeProvider, cancellationToken).ConfigureAwait(false) is { } failure)
            {
                throw new WebTransportException(failure.ExitCode, failure.Message);
            }

            return (state, channel, verifier);
        }
        catch (SocketException refused)
        {
            walk.Refused(channel.ServerEndPoint);
            refusal = refused;
        }
        catch (WebTransportException failed)
        {
            refusal = failed;
        }

        await DisposeAsync(state, channel).ConfigureAwait(false);

        throw refusal;
    }

    private static async ValueTask DisposeAsync(QuicClientConnectionState state, IDatagramChannel channel)
    {
        state.Dispose();
        await channel.DisposeAsync().ConfigureAwait(false);
    }
}

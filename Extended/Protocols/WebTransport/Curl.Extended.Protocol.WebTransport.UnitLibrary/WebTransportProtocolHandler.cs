using System.Net.Sockets;
using Curl.Extended.Protocol.WebTransport.Session;
using Curl.Extension.Abstractions;
using Curl.Http3;
using Curl.HttpDatagram;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>
/// Serves <c>webtransport://host[:port]/path[?query]</c> (ADR-1089): dials HTTP/3 over QUIC, opens a
/// WebTransport session at <c>https://host[:port]/path</c>, sends the <c>-d</c> data on a bidirectional
/// stream (the default, <c>wt=bidi</c>), a unidirectional stream (<c>wt=uni</c>) or in a datagram
/// (<c>wt=datagram</c>), and writes the server's answer. Through an HTTP or HTTPS proxy (<c>-x</c>, <c>ALL_PROXY</c>) QUIC
/// runs in a CONNECT-UDP tunnel (RFC 9298, BL-6468), through a SOCKS5 proxy through its UDP relay (RFC 1928 section 7,
/// BL-6469); through a SOCKS4 proxy without <c>--masque</c> the transfer is refused
/// with exit 97 and nothing is sent (ADR-1546).
/// </summary>
public sealed class WebTransportProtocolHandler : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Header | RequestOptions.Cookie;

    // The dial for a transfer, or null when it would bypass the transfer's proxy.
    private readonly Func<ITransferContext, Func<WebTransportRequest, ITransferEvents, CancellationToken, ValueTask<IMultiplexedConnection>>?> dialFor;

    /// <summary>Initializes a handler that dials through curl's datagram connector and judges certificates with curl's TLS.</summary>
    /// <param name="connector">Opens the UDP channel.</param>
    /// <param name="tlsProvider">Judges the server's certificate chain.</param>
    /// <param name="tunnelConnector">
    /// curl's connector, which opens the CONNECT-UDP tunnel through an HTTP or HTTPS proxy and the UDP relay through a SOCKS5 one; <see langword="null" />, the
    /// default, for none, and every proxied transfer is then refused.
    /// </param>
    public WebTransportProtocolHandler(IDatagramConnector connector, ITlsProvider tlsProvider, IConnector? tunnelConnector = null) =>
        dialFor = context => DialerThrough(ProxyDatagramRoute.ConnectorFor(context, connector, tunnelConnector), context, tlsProvider);

    // The dial over the routed connector, or null when a proxy is selected and the connector does not reach targets through one.
    private static Func<WebTransportRequest, ITransferEvents, CancellationToken, ValueTask<IMultiplexedConnection>>? DialerThrough(IDatagramConnector routed, ITransferContext context, ITlsProvider tlsProvider) =>
        context.Proxy is not null && routed is not IProxyDatagramConnector ? null : DialerOf(routed, tlsProvider);

    private static Func<WebTransportRequest, ITransferEvents, CancellationToken, ValueTask<IMultiplexedConnection>> DialerOf(IDatagramConnector connector, ITlsProvider tlsProvider)
    {
        WebTransportQuicDialer dialer = new(connector, CertificateVerifierFactory(tlsProvider), TimeProvider.System);
        return (request, events, cancellationToken) => dialer.DialAsync(request, events, cancellationToken);
    }

    /// <summary>Gives the factory that makes each host's certificate verifier over curl's TLS.</summary>
    /// <param name="tlsProvider">Judges the server's certificate chain.</param>
    /// <returns>The factory, taking the host name.</returns>
    internal static Func<string, TlsProviderCertificateVerifier> CertificateVerifierFactory(ITlsProvider tlsProvider) =>
        host => new TlsProviderCertificateVerifier(tlsProvider, host);

    /// <summary>Initializes a handler that dials with <paramref name="dial" />, so a test runs it over an in-memory connection.</summary>
    /// <param name="dial">Gives the HTTP/3 connection for a request.</param>
    internal WebTransportProtocolHandler(Func<WebTransportRequest, CancellationToken, ValueTask<IMultiplexedConnection>> dial)
        : this((request, _, cancellationToken) => dial(request, cancellationToken))
    {
    }

    /// <summary>
    /// Initializes a handler that dials with <paramref name="dial" />, which also gets the transfer's events; a proxied
    /// transfer is refused, as <paramref name="dial" /> reaches no proxy.
    /// </summary>
    /// <param name="dial">Gives the HTTP/3 connection for a request, reporting the connection to the events.</param>
    internal WebTransportProtocolHandler(Func<WebTransportRequest, ITransferEvents, CancellationToken, ValueTask<IMultiplexedConnection>> dial) =>
        dialFor = context => context.Proxy is null ? dial : null;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["webtransport"];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return await WholeResultTransfer.RunAsync(context, output => TransferAsync(context, output)).ConfigureAwait(false);
        }
        catch (WebTransportException failure)
        {
            return TransferResult.Failure(failure.ExitCode, ServerTextEscaping.EscapeControlCharacters(failure.Message));
        }
        catch (SocketException failure) when (failure.SocketErrorCode == SocketError.ConnectionReset && !DatagramAddressWalk.IsPortUnreachable(failure))
        {
            // A CONNECT-UDP tunnel the proxy reset or closed fails the QUIC receive this way (EXT-187, BL-6592), as for coap and dns; the refusal of a closed UDP port (a DatagramPortUnreachableException) is left to the engine, which reports the connect failure, exit 7 (EXT-197).
            return TransferResult.Failure(CurlExitCode.RecvError, "Recv failure: Connection was reset");
        }
        catch (Exception failure) when (failure is IOException or Http3Exception or QpackException or HttpDatagramException)
        {
            return TransferResult.Failure(CurlExitCode.RecvError, ServerTextEscaping.EscapeControlCharacters($"WebTransport session failed: {failure.Message}"));
        }
    }

    /// <summary>
    /// Gives the dial for a transfer, or fails one whose proxy the dial would bypass: a proxy is selected (<c>-x</c>,
    /// <c>ALL_PROXY</c>) and the routed datagram connector does not reach targets through one (a SOCKS4 proxy without
    /// <c>--masque</c>), so the QUIC connection would go straight to the server (EXT-153, ADR-1546).
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The dial.</returns>
    /// <exception cref="WebTransportException">The dial would bypass the proxy (exit 97).</exception>
    private Func<WebTransportRequest, ITransferEvents, CancellationToken, ValueTask<IMultiplexedConnection>> DialReachingProxyOf(ITransferContext context) =>
        dialFor(context) ?? throw new WebTransportException(CurlExitCode.Proxy, $"webtransport:// cannot go through the proxy {context.Proxy!.Host}:{context.Proxy.Port}: WebTransport runs over QUIC on UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, or --noproxy to connect directly");

    private async ValueTask<TransferResult> TransferAsync(ITransferContext context, Stream output)
    {
        var dial = DialReachingProxyOf(context);
        ReadOnlyMemory<byte>? body = context.PostData;
        if (body is null && context.Upload is { } upload)
        {
            using MemoryStream file = new();
            await upload.CopyToAsync(file, context.CancellationToken).ConfigureAwait(false);
            body = file.ToArray();
        }

        WebTransportRequest request = WebTransportRequest.Of(context.Url, body);
        await using IMultiplexedConnection connection = await dial(request, context.Events, context.CancellationToken).ConfigureAwait(false);
        context.Progress.ReportTransferStarted();
        long written = await new WebTransportSession(connection, context, output).RunAsync(request).ConfigureAwait(false);
        return TransferResult.Success(written);
    }
}

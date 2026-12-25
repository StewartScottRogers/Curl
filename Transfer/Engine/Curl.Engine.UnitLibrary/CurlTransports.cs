using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The production transports one run builds, and the pieces they were built from, kept
/// so the composition can be checked without opening a socket.
/// </summary>
/// <param name="DnsResolver">
/// The one resolver both connectors share: <see cref="DohDnsResolver" /> (or
/// <see cref="UnusableDohUrlResolver" />) when <c>--doh-url</c> is given (BL-642), otherwise
/// <see cref="DnsServerResolver" /> when a c-ares option is given (BL-694), otherwise <see cref="SystemDnsResolver" />.
/// </param>
/// <param name="TimeProvider">The clock both connectors share.</param>
/// <param name="TcpDialer">
/// Opens the plaintext TCP connections <see cref="TcpConnector" /> dials, with the options' socket options; under an
/// <see cref="EngineDialing" /> the connector dials through that one's dialer instead (ADR-0658).
/// </param>
/// <param name="TlsClientOptions">The settings <see cref="TlsProvider" /> applies to every handshake.</param>
/// <param name="TlsProvider">
/// Upgrades a TCP connection to TLS with the client <see cref="TlsClientRouting" /> chooses for
/// <see cref="TlsClientOptions" />: <see cref="SslStreamTlsProvider" /> or <see cref="HandBuiltTlsProvider" />.
/// </param>
/// <param name="ProxyTlsClientOptions">The settings <see cref="ProxyTlsProvider" /> applies to the handshake to an HTTPS proxy.</param>
/// <param name="ProxyTlsProvider">Runs the handshake to an HTTPS proxy with the client <see cref="TlsClientRouting" /> chooses for <see cref="ProxyTlsClientOptions" />.</param>
/// <param name="ProxyTunnelOptions">
/// The <c>User-Agent</c> and credential encoding of the CONNECT request <see cref="TcpConnector" />
/// sends to tunnel through an HTTP proxy.
/// </param>
/// <param name="QuicDialer">
/// Opens the QUIC connections <see cref="TcpConnector" /> hands it for <c>--http3</c> and
/// <c>--http3-only</c>, judging the server's certificate with <see cref="TlsClientOptions" /> (ADR-0144).
/// </param>
/// <param name="TcpConnector">
/// Connects the TCP protocols, with TLS when the target asks for it, and resolves each QUIC
/// connection's host for <see cref="QuicDialer" />.
/// </param>
/// <param name="UdpDatagramConnector">
/// Opens the UDP channels the datagram protocols use: a <c>UdpDatagramConnector</c>, or an
/// <see cref="EngineDialing" />'s datagram connector (ADR-0658).
/// </param>
/// <param name="PoolingConnector">
/// The option group's connection pool over <see cref="TcpConnector" />: every TCP handler connects
/// through it, so a later URL to the same pool key reuses an earlier URL's connection, and the
/// group's dispatch disposes it when the group ends, which closes a pool of its own and leaves the
/// run's shared <see cref="ConnectionCache" /> to the runner (ADR-0050, ADR-0285).
/// </param>
/// <param name="DiagnosticLog">The run's diagnostic log the authenticators were composed with (BL-923); <see langword="null" /> for none.</param>
/// <param name="TracesFtp">Whether the FTP handler writes the <c>--trace-config ftp</c> lines (<c>EngineComposition.TracesFtp</c>, BL-1162).</param>
/// <param name="TracesSmtp">Whether the SMTP handler writes the <c>--trace-config smtp</c> lines (<c>EngineComposition.TracesSmtp</c>, BL-1163).</param>
/// <param name="TracesWs">Whether the WebSocket handler writes the <c>--trace-config ws</c> lines (<c>EngineComposition.TracesWs</c>, BL-1164).</param>
/// <param name="TracesSsh">Whether the SSH handler writes the <c>--trace-config ssh</c> lines (<c>EngineComposition.TracesSsh</c>, BL-1166).</param>
/// <param name="TracesHttp2">Whether the HTTP handler writes the <c>--trace-config http/2</c> lines (<c>EngineComposition.TracesHttp2</c>, BL-1167).</param>
/// <param name="TracesHttp3">Whether the HTTP handler writes the <c>--trace-config http/3</c> lines (<c>EngineComposition.TracesHttp3</c>, BL-1168).</param>
/// <param name="TracesRead">Whether the HTTP handler writes an HTTP/1.x request body's <c>--trace-config read</c> lines (<c>EngineComposition.TracesRead</c>, BL-1189).</param>
internal sealed record CurlTransports(
    IDnsResolver DnsResolver,
    TimeProvider TimeProvider,
    TcpDialer TcpDialer,
    TlsClientOptions TlsClientOptions,
    ITlsProviderWithWarnings TlsProvider,
    TlsClientOptions ProxyTlsClientOptions,
    ITlsProviderWithWarnings ProxyTlsProvider,
    HttpProxyTunnelOptions ProxyTunnelOptions,
    QuicDialer QuicDialer,
    TcpConnector TcpConnector,
    IDatagramConnector UdpDatagramConnector,
    PoolingConnector PoolingConnector,
    IDiagnosticLog? DiagnosticLog = null,
    bool TracesFtp = false,
    bool TracesSmtp = false,
    bool TracesWs = false,
    bool TracesSsh = false,
    bool TracesHttp2 = false,
    bool TracesHttp3 = false,
    bool TracesRead = false) : IAsyncDisposable
{
    /// <summary>
    /// Gets the TLS provider an extension's connection hook runs curl's handshakes through: <see cref="TlsProvider" />, and
    /// <see cref="ProxyTlsProvider" /> for an HTTPS forward proxy (ADR-1827).
    /// </summary>
    public ITlsProvider ConnectionHookTlsProvider => new ForwardProxyAwareTlsProvider(TlsProvider, ProxyTlsProvider);

    /// <summary>
    /// Closes the connections the <c>--doh-url</c> resolver keeps for later queries, when
    /// <see cref="DnsResolver" /> is that <see cref="DohDnsResolver" /> (ADR-1441), which whoever builds the
    /// transports does once their transfers are done, except for a library handle's transports, whose resolver its
    /// <see cref="KeptDohResolver" /> keeps and closes (ADR-1453). Any other resolver, which an <see cref="EngineDialing" />'s
    /// caller may own, is left alone, as are the pooled connections: whoever holds <see cref="PoolingConnector" />
    /// disposes it.
    /// </summary>
    /// <returns>A task that completes once the kept connections are closed.</returns>
    public ValueTask DisposeAsync() => DnsResolver is DohDnsResolver doh ? doh.DisposeAsync() : ValueTask.CompletedTask;
}

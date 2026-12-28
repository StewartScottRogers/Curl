using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// One connection a <see cref="PoolingConnector" /> opened, with what it must report again
/// when the connection is reused: its key, curl's number for it, its local end point and the
/// server's certificates, the Unix domain socket it was dialled through and the <c>--connect-to</c>
/// destination it was dialled to.
/// </summary>
/// <param name="Key">The key it is pooled under, or <see langword="null" /> when it is never pooled.</param>
/// <param name="Connection">The connection the inner connector opened.</param>
/// <param name="ConnectionNumber">curl's number for it, counted from <c>0</c>.</param>
/// <param name="LocalEndPoint">The local address and port it was opened from, or <see langword="null" />.</param>
/// <param name="PeerCertificates">The DER of every certificate the server sent when it was opened.</param>
/// <param name="UnixSocketPath">
/// The path of the Unix domain socket it was dialled through, or <see langword="null" /> for a TCP
/// connection (BL-884).
/// </param>
/// <param name="MappedHost">
/// The host a <c>--connect-to</c> mapping or alt-svc alternative sent it to, or
/// <see langword="null" /> when it went to the target's own host (BL-975).
/// </param>
/// <param name="MappedPort">The port beside <paramref name="MappedHost" />; <c>0</c> when there is none.</param>
internal sealed record PoolEntry(
    ConnectionPoolKey? Key,
    IConnection Connection,
    long ConnectionNumber,
    IPEndPoint? LocalEndPoint,
    IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates,
    string? UnixSocketPath,
    string? MappedHost,
    int MappedPort)
{
    /// <summary>
    /// Gets or sets the timestamp, on the pool's <see cref="TimeProvider" />, at which the
    /// connection last went idle.
    /// </summary>
    public long IdleSince { get; set; }

    /// <summary>Gets the server the connection was opened for and its route there, or <see langword="null" /> when the connector did not say.</summary>
    public TlsSessionPeer? TlsSessionPeer { get; init; }

    /// <summary>
    /// Gets the timestamp, on the pool's <see cref="TimeProvider" />, at which the connection was
    /// opened, which <see cref="PoolingConnector.MaximumConnectionLifetime" /> is measured from.
    /// </summary>
    public long OpenedAt { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether a read on the connection found the end of the
    /// server's stream: the server has closed it, so curl 8.21.0 reports it dead instead of
    /// reusing it (ADR-0112).
    /// </summary>
    public bool HasReadPeerClose { get; set; }

    /// <summary>
    /// Gets the cache's <see cref="ConnectionCache.OpeningOwner" /> when the connection was opened, which
    /// <see cref="ConnectionCache.CloseIdleOwnedByAsync" /> closes it for, or <see langword="null" /> for none.
    /// </summary>
    public object? Owner { get; init; }

    /// <summary>
    /// Gets or sets the protocol session a transfer left with the connection, such as its
    /// HTTP/2 session, or <see langword="null" /> when none did (BL-817).
    /// </summary>
    public IConnectionSession? Session { get; set; }

    /// <summary>
    /// Gets where HTTP Negotiate authentication to the origin stands on the connection, kept
    /// for every lease of it (BL-6730).
    /// </summary>
    public HttpNegotiateConnectionState NegotiateState { get; } = new();

    /// <summary>
    /// Gets where HTTP Negotiate authentication to the forward proxy stands on the connection, kept
    /// for every lease of it (BL-7104).
    /// </summary>
    public HttpNegotiateConnectionState ProxyNegotiateState { get; } = new();

    /// <summary>
    /// Gets or sets the identity NTLM or Negotiate authenticated the connection for at the origin, whose
    /// requests alone it then carries, or <see langword="null" /> while any request may use it (ADR-1677).
    /// </summary>
    public ConnectionAuthentication? AuthenticatedAs { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Negotiate authenticated the connection to its proxy, so it
    /// carries only transfers that may answer the proxy with Negotiate (ADR-1677). The proxy's credential is
    /// part of the <see cref="Key" />.
    /// </summary>
    public bool IsProxyAuthenticatedWithNegotiate { get; set; }

    /// <summary>
    /// Gets a value indicating whether the origin or the proxy knows the connection by an identity, which
    /// a transfer that may use it takes before one nobody authenticated on, as curl 8.24.0 does (ADR-1677).
    /// </summary>
    public bool IsAuthenticated => AuthenticatedAs is not null || IsProxyAuthenticatedWithNegotiate;

    /// <summary>
    /// Tells whether a transfer may use the connection without acting as the identity another transfer
    /// authenticated it for, at the origin or at the proxy (STD-520, ADR-1677).
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <param name="proxyAuthSchemes">The schemes the transfer may answer its proxy with.</param>
    /// <returns><see langword="true" /> when it may.</returns>
    public bool ServesIdentityOf(ConnectTarget target, HttpAuthSchemes proxyAuthSchemes) =>
        AuthenticatedAs?.Serves(target) != false
            && (!IsProxyAuthenticatedWithNegotiate || (proxyAuthSchemes & HttpAuthSchemes.Negotiate) != 0);

    /// <summary>
    /// Gets a value indicating whether the connection spoke HTTP/2 from when it was opened: it agreed
    /// <c>h2</c> with ALPN, or a connector allowing HTTP/2 alone (prior knowledge) opened it over
    /// cleartext straight to the origin, with no proxy and no ALPN protocol.
    /// </summary>
    public bool OpenedAsHttp2 { get; init; }

    /// <summary>
    /// Gets the HTTP version the connection speaks: HTTP/2 when <see cref="OpenedAsHttp2" /> or its
    /// <see cref="Session" /> multiplexes, as after an h2c upgrade, else HTTP/1.x (ADR-1491).
    /// </summary>
    public ReusableHttpVersions HttpVersionSpoken =>
        OpenedAsHttp2 || Session?.ConcurrentTransferLimit is not null ? ReusableHttpVersions.Http2 : ReusableHttpVersions.Http1;

    /// <summary>
    /// Gets or sets how many transfers hold a lease of the connection: one, or more while its
    /// <see cref="Session" /> multiplexes them (BL-717). Read and written under the pool's lock.
    /// </summary>
    public int LeaseCount { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a lease ended without marking the connection
    /// reusable: no new transfer shares it, and it closes when its last lease ends.
    /// </summary>
    public bool IsShareBarred { get; set; }

    /// <summary>
    /// Gets or sets what transfers waiting to learn whether the connection multiplexes wait on,
    /// or <see langword="null" /> once that is known (BL-717).
    /// </summary>
    public MultiplexingNegotiation? Negotiation { get; set; }

    /// <summary>
    /// Closes the connection, first letting its <see cref="Session" />, if any, write what
    /// its protocol sends before a connection closes, such as HTTP/2's GOAWAY.
    /// </summary>
    /// <returns>A task that completes when the connection is closed.</returns>
    public async ValueTask CloseAsync()
    {
        if (Session is not null)
        {
            await Session.ShutDownAsync(CancellationToken.None);
        }

        await Connection.DisposeAsync();
    }
}

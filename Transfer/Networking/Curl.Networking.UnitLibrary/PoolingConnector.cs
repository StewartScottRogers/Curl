using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// An <see cref="IConnector" /> that keeps connections open after a transfer and hands one
/// to the next transfer with the same <see cref="ConnectionPoolKey" />, as curl's connection
/// cache does for one command line (ADR-0050).
/// </summary>
/// <remarks>
/// <para>
/// Every connection it returns is a <see cref="PooledConnection" />. A handler that calls
/// <see cref="IConnection.MarkReusable" /> before disposing it returns it to the pool; any
/// other dispose closes it. A connection in use is not in the pool, so no idle connection is
/// ever handed to two transfers, and concurrent calls are safe.
/// </para>
/// <para>
/// The pool holds at most <see cref="MaximumIdleConnections" /> idle connections across all
/// keys, closing the oldest when one more is returned, and drops a connection idle for longer
/// than <see cref="MaximumIdleTime" />, measured on the injected <see cref="TimeProvider" />.
/// Connections are numbered from <c>0</c> in the order the inner connector opens them, or
/// fails to (ADR-0109).
/// </para>
/// <para>
/// The idle and leased connections, their numbering and the clock live in a
/// <see cref="ConnectionCache" />. Each <c>-:</c>/<c>--next</c> option group has a connector of
/// its own over the run's one cache, with its own inner connector and its
/// <c>configuration</c>, so a later group reuses an earlier group's connection only when their
/// configurations are equal, as curl 8.21.0 shares its connection cache between groups and
/// reuses a connection only for matching TLS and proxy settings (ADR-0285, BL-754).
/// </para>
/// </remarks>
public sealed class PoolingConnector : IConnector, IAsyncDisposable
{
    /// <summary>
    /// The most idle connections the pool holds, across all keys: curl 8.21.0's
    /// connection cache size, measured as <c>6/5</c> when a sixth was returned.
    /// </summary>
    public const int MaximumIdleConnections = 5;

    private readonly IConnector _innerConnector;
    private readonly ConnectionCache _cache;
    private readonly object? _configuration;
    private readonly ConnectToMappings? _connectTo;
    private readonly bool _ownsCache;

    /// <summary>
    /// Creates a pool of its own, which <see cref="DisposeAsync" /> closes.
    /// </summary>
    /// <param name="innerConnector">Opens a connection when the pool has none for the key.</param>
    /// <param name="timeProvider">Measures how long each connection has been idle.</param>
    public PoolingConnector(IConnector innerConnector, TimeProvider timeProvider)
        : this(innerConnector, new ConnectionCache(timeProvider), configuration: null)
    {
        _ownsCache = true;
    }

    /// <summary>
    /// Creates a connector over <paramref name="cache" />, which other connectors may share and
    /// whose owner closes it; <see cref="DisposeAsync" /> leaves it open.
    /// </summary>
    /// <param name="innerConnector">Opens a connection when the cache has none for the key.</param>
    /// <param name="cache">The connections this connector shares with the others over it.</param>
    /// <param name="configuration">
    /// What else a connection must have been opened with to be handed to this connector's
    /// transfers, compared with <see cref="object.Equals(object?)" />; <see langword="null" /> for nothing.
    /// </param>
    /// <param name="connectTo">
    /// The <c>--connect-to</c> mappings this connector's targets are dialled through, or
    /// <see langword="null" /> for none: a connection is shared only with a target sent to the same
    /// host and port (<see cref="ConnectionPoolKey.ConnectToAuthority" />, BL-2164).
    /// </param>
    public PoolingConnector(IConnector innerConnector, ConnectionCache cache, object? configuration, ConnectToMappings? connectTo = null)
    {
        ArgumentNullException.ThrowIfNull(innerConnector);
        ArgumentNullException.ThrowIfNull(cache);
        _innerConnector = innerConnector;
        _cache = cache;
        _configuration = configuration;
        _connectTo = connectTo;
    }

    /// <summary>
    /// Gets a value indicating whether a transfer waits for a connection with its key that is
    /// being opened, or may yet multiplex, instead of opening one of its own: curl's
    /// <c>CURLOPT_PIPEWAIT</c>, which <c>-Z</c> sets unless <c>--parallel-immediate</c> is given
    /// (measured, BL-717 Notes). A connection may multiplex until its session is known when it
    /// agreed <c>h2</c> with ALPN, or when it is plain TCP straight to the origin and
    /// <see cref="PlainTcpMayMultiplex" /> says it may speak HTTP/2 with prior knowledge.
    /// </summary>
    public bool WaitsForMultiplexing { get; init; }

    /// <summary>
    /// Gets a value indicating whether a plain TCP connection straight to the origin may multiplex,
    /// so that <see cref="WaitsForMultiplexing" /> waits for its session: <see langword="true" /> unless
    /// the option group speaks HTTP/1.x over cleartext, whose connection curl 8.22.0 knows carries one
    /// transfer at a time once it is open, so a transfer released while it is busy opens its own
    /// (CGR-172, ADR-0937).
    /// </summary>
    public bool PlainTcpMayMultiplex { get; init; } = true;

    /// <summary>
    /// Gives a connector over the same <see cref="ConnectionCache" />, configuration and
    /// <see cref="WaitsForMultiplexing" /> that opens new connections through
    /// <paramref name="innerConnector" /> instead, for the second connections of a transfer that
    /// already has one: what it opens takes no connection number and carries <c>-1</c>, as curl 8.24.0
    /// numbers no FTP data connection (BL-7312). Its <see cref="DisposeAsync" /> leaves the cache to
    /// this connector's owner. FTP's passive data connections go through one over
    /// <see cref="TcpConnector.ForFtpDataConnections" /> (BL-797).
    /// </summary>
    /// <param name="innerConnector">Opens a connection when the cache has none for the key.</param>
    /// <returns>The connector.</returns>
    public PoolingConnector Over(IConnector innerConnector) =>
        new(innerConnector, _cache, _configuration, _connectTo) { WaitsForMultiplexing = WaitsForMultiplexing, PlainTcpMayMultiplex = PlainTcpMayMultiplex, MaximumConnectionLifetime = MaximumConnectionLifetime, FreshConnect = FreshConnect, ForbidReuse = ForbidReuse, ReusableHttpVersions = ReusableHttpVersions, ProxyAuthSchemes = ProxyAuthSchemes, _presetConnectionNumber = NoConnectionNumber };

    private const long NoConnectionNumber = -1;

    // The number a connection this connector opens holds before it opens: none, so it takes the pool's next one,
    // except over a connector from Over, whose connections hold -1 and take none.
    private long? _presetConnectionNumber;

    /// <summary>
    /// Gets the HTTP versions a pooled TCP connection may speak for this connector's <c>http</c> and
    /// <c>https</c> transfers to reuse or share it, <see cref="Networking.ReusableHttpVersions.Any" />
    /// by default: a connection speaks HTTP/2 when it agreed <c>h2</c> with ALPN, was opened by a
    /// connector allowing HTTP/2 alone over cleartext straight to the origin with no ALPN protocol,
    /// or holds a session that multiplexes, and HTTP/1.x otherwise (ADR-1491). A QUIC connection and
    /// another scheme's are not judged by it.
    /// </summary>
    public ReusableHttpVersions ReusableHttpVersions { get; init; } = ReusableHttpVersions.Any;

    /// <summary>
    /// Gets what the inner connector's handshake for HTTP over TLS to an origin offers through ALPN (ADR-1066).
    /// </summary>
    public IReadOnlyList<string> HttpOverTlsApplicationProtocols => _innerConnector.HttpOverTlsApplicationProtocols;

    /// <summary>
    /// Gets a value indicating whether this connector's transfers open a new connection although the pool holds an
    /// idle or shareable one with their key: curl's <c>CURLOPT_FRESH_CONNECT</c>. The connection it opens is pooled
    /// afterwards like any other, unless <see cref="ForbidReuse" /> is also set (BL-3326).
    /// </summary>
    public bool FreshConnect { get; init; }

    /// <summary>
    /// Gets a value indicating whether this connector's transfers close their connection when they end instead of
    /// returning it to the pool, and let no other transfer share it meanwhile: curl's <c>CURLOPT_FORBID_REUSE</c> (BL-3326).
    /// </summary>
    public bool ForbidReuse { get; init; }

    /// <summary>
    /// Gets the schemes this connector's transfers may answer their proxy with, as <c>--proxy-negotiate</c> and
    /// <c>--proxy-anyauth</c> pick them: a connection Negotiate authenticated to its proxy is handed out only when
    /// they include <see cref="HttpAuthSchemes.Negotiate" /> (ADR-1677). <see cref="HttpAuthSchemes.Basic" />, libcurl's default, unless set.
    /// </summary>
    public HttpAuthSchemes ProxyAuthSchemes { get; init; } = HttpAuthSchemes.Basic;

    /// <summary>
    /// Gets the longest since it was opened that a connection may be reused by this connector's
    /// transfers: curl's <c>CURLOPT_MAXLIFETIME_CONN</c>, 24 hours by default, <see cref="TimeSpan.Zero" />
    /// for no limit. An idle connection opened longer ago is closed with <c>shutting down connection #N</c>
    /// instead of being reused, as curl's connection cache does (BL-2730).
    /// </summary>
    public TimeSpan MaximumConnectionLifetime { get; init; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Gives a datagram connector that opens channels through <paramref name="datagramConnector" />
    /// and numbers each open in this pool's sequence, as curl 8.21.0 numbers a TFTP transfer's
    /// connection with the TCP connections before it (BL-969).
    /// </summary>
    /// <param name="datagramConnector">Opens the channels.</param>
    /// <returns>The numbering connector.</returns>
    public IDatagramConnector NumberingDatagrams(IDatagramConnector datagramConnector)
    {
        ArgumentNullException.ThrowIfNull(datagramConnector);
        return new ConnectionNumberingDatagramConnector(datagramConnector, _cache);
    }

    /// <summary>
    /// Has the inner <see cref="TcpConnector" /> resolve a name and report curl's resolve and DNS cache
    /// lines (<see cref="TcpConnector.ReportResolveAsync" />), for a handler that sends to the name over
    /// no connection of this pool, as TFTP does to a SOCKS proxy (BL-6136). Over any other inner
    /// connector nothing is resolved or reported.
    /// </summary>
    /// <param name="host">The name to resolve.</param>
    /// <param name="port">The port it is resolved for.</param>
    /// <param name="events">The transfer's events.</param>
    /// <param name="cancellationToken">Cancels the look-up.</param>
    /// <returns>A task that ends when the lines are reported.</returns>
    public ValueTask ReportResolveAsync(string host, int port, ITransferEvents events, CancellationToken cancellationToken) =>
        _innerConnector is TcpConnector tcpConnector
            ? tcpConnector.ReportResolveAsync(host, port, events, cancellationToken)
            : ValueTask.CompletedTask;

    /// <summary>
    /// Gets the count this pool numbers its connections in, for a handler that numbers a
    /// transfer as a connection without connecting: curl 8.21.0 numbers a <c>file://</c>
    /// transfer with the connections before it (BL-977).
    /// </summary>
    public IConnectionNumbers ConnectionNumbers => _cache;

    /// <summary>
    /// Gets the longest a connection may sit idle and still be reused: 118 seconds, curl's
    /// <c>CURLOPT_MAXAGE_CONN</c> default.
    /// </summary>
    public static TimeSpan MaximumIdleTime { get; } = TimeSpan.FromSeconds(118);

    /// <inheritdoc />
    /// <remarks>
    /// When the pool holds an idle connection with the target's key it reports
    /// <see cref="ITransferEvents.ReportConnectionReused" /> on the target's
    /// <see cref="ConnectTarget.Events" /> and returns it at once with
    /// <see cref="ConnectResult.IsReused" /> set, its original
    /// <see cref="ConnectResult.ConnectionNumber" />, <see cref="ConnectResult.LocalEndPoint" />
    /// and <see cref="ConnectResult.PeerCertificates" />, and no
    /// <see cref="ConnectResult.Timings" />. Otherwise it asks the inner connector and gives
    /// its result the next number, a failure's included, as curl 8.21.0 numbers a failed
    /// connection too (ADR-0109). A target without
    /// <see cref="ConnectTarget.PoolScheme" /> is never served from the pool. A reuse is
    /// reported <c>with proxy</c> for a forward-proxy target and for a tunnelled one, which
    /// names the proxy's host, as curl 8.21.0 prints it (BL-360). An idle connection on which a
    /// read found the server's close is not handed out: it is reported with curl 8.21.0's
    /// <c>Connection N seems to be dead, terminating</c> and <c>shutting down connection #N</c>,
    /// closed, and the next idle one with the key is tried (ADR-0112). So is one whose peer closed
    /// it (<see cref="IConnection.HasPeerClosed" />) or, unless it multiplexes, has bytes waiting
    /// (<see cref="IConnection.HasInputPending" />), however short a time it sat idle, as
    /// curl 8.24.0 asks every idle connection before it reuses it (ADR-1650, which replaced
    /// ADR-0467's one-second rule). An <c>rtsp</c> or <c>rtsps</c> connection is never asked: curl 8.24.0
    /// reuses it and the request fails on it (ADR-1671).
    /// <para>
    /// Before any of that, a connection in use with the key whose session carries several
    /// transfers at once (<see cref="IConnectionSession.ConcurrentTransferLimit" />, once
    /// <see cref="IConnectionSession.ConcurrentTransferLimitSettled" />) and has a
    /// stream to spare is shared: curl 8.21.0's <c>Multiplexed connection found</c> is reported
    /// and the reuse as above. One whose streams are all taken is reported as curl's
    /// <c>MAX_CONCURRENT_STREAMS reached, skip (N)</c>, N the transfers on it, and passed over.
    /// With <see cref="WaitsForMultiplexing" />, a connection with the key that is still being
    /// opened, or that may multiplex and has no session yet, is waited for first (BL-717), until
    /// a connection with the key has held a session that carries one transfer at a time (CGR-171).
    /// </para>
    /// </remarks>
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        cancellationToken.ThrowIfCancellationRequested();

        return await ConnectThroughPoolAsync(
            target,
            ConnectionPoolKey.Of(target, _configuration, _connectTo),
            token => _innerConnector.ConnectAsync(target, token),
            isQuic: false,
            cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Asks the inner connector for a new QUIC connection every time, unpooled; HTTP/3 transfers
    /// are pooled through <see cref="ConnectMultiplexedSessionAsync" />.
    /// </remarks>
    public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        _innerConnector.ConnectMultiplexedAsync(target, cancellationToken);

    /// <inheritdoc />
    /// <remarks>Asks the inner connector for a new tunnel every time, unpooled, as a datagram channel is never shared.</remarks>
    public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        _innerConnector.OpenUdpTunnelAsync(target, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// Pools the session as <see cref="ConnectAsync" /> pools a connection, under a key of its own
    /// that no TCP connection shares (BL-735): a session in use with a stream to spare
    /// (<see cref="IConnectionSession.ConcurrentTransferLimit" />) is shared with curl's
    /// <c>Multiplexed connection found</c>, an idle one is reused, and otherwise the inner
    /// connector opens a new one, numbered next. The session is known as soon as it is open,
    /// so transfers waiting for multiplexing (<see cref="WaitsForMultiplexing" />) wait only
    /// for the QUIC handshake. A failed QUIC connect is not numbered: <c>--http3</c> races it
    /// against a TCP connect, which curl numbers as the same connection (ADR-0338). A token that is
    /// already cancelled reaches the inner connector, which writes curl's lines for a time limit
    /// that passed before the dial (BL-7279).
    /// </remarks>
    public async ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(
        ConnectTarget target,
        Func<IMultiplexedConnection, IConnection> openSession,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(openSession);

        return await ConnectThroughPoolAsync(
            target,
            ConnectionPoolKey.Of(target, _configuration, _connectTo) is { } key ? key with { IsQuic = true } : null,
            token => _innerConnector.ConnectMultiplexedSessionAsync(target, openSession, token),
            isQuic: true,
            cancellationToken);
    }

    /// <summary>
    /// Closes the pool when this connector made it (<see cref="ConnectionCache.DisposeAsync" />);
    /// does nothing to a <see cref="ConnectionCache" /> it was given, which its owner closes.
    /// Wherever the pool closes a connection - there, evicted, expired or found dead - the
    /// protocol session it holds is shut down first (<see cref="IConnectionSession.ShutDownAsync" />),
    /// as curl sends HTTP/2's GOAWAY (BL-817).
    /// </summary>
    /// <returns>A task that completes when every idle connection is closed.</returns>
    public ValueTask DisposeAsync() => _ownsCache ? _cache.DisposeAsync() : ValueTask.CompletedTask;

    /// <summary>
    /// Puts <paramref name="entry" /> back in the pool, closing the oldest idle connection
    /// when that makes one more than <see cref="ConnectionCache.IdleConnectionLimit" /> and reporting it on
    /// <paramref name="events" /> as curl does.
    /// </summary>
    /// <param name="entry">The connection a <see cref="PooledConnection" /> is handing back.</param>
    /// <param name="events">The events of the transfer handing it back.</param>
    /// <returns>A task that completes when any connection being dropped is closed.</returns>
    internal async ValueTask ReturnAsync(PoolEntry entry, ITransferEvents events)
    {
        List<PoolEntry> closing;
        PoolEntry? evicted = null;
        var heldCount = 0;

        lock (_cache.Gate)
        {
            if (_cache.IsDisposed)
            {
                closing = [entry];
            }
            else
            {
                closing = RemoveExpired();
                entry.IdleSince = _cache.TimeProvider.GetTimestamp();
                _cache.Idle.Add(entry);
                heldCount = _cache.Idle.Count;
                evicted = heldCount > _cache.IdleConnectionLimit ? RemoveOldest() : null;
            }
        }

        if (evicted is not null)
        {
            events.ReportInfo($"Connection pool is full, closing the oldest of {heldCount}/{_cache.IdleConnectionLimit}");
            events.ReportInfo($"shutting down connection #{evicted.ConnectionNumber}");
            closing.Add(evicted);
        }

        await ConnectionCache.CloseAllAsync(closing);
    }

    /// <summary>
    /// Ends one lease of <paramref name="entry" />, one that did not mark it reusable stopping
    /// any new transfer from sharing it. While other transfers still hold leases the connection
    /// stays with them; after the last it is no longer in use, and the caller hands it back
    /// with <see cref="HandBackAsync" />.
    /// </summary>
    /// <param name="entry">The connection a <see cref="PooledConnection" /> is handing back.</param>
    /// <param name="isReusable">Whether the lease marked it reusable.</param>
    /// <returns><see langword="true" /> while another transfer still holds a lease of it.</returns>
    internal bool EndLease(PoolEntry entry, bool isReusable)
    {
        lock (_cache.Gate)
        {
            entry.IsShareBarred |= !isReusable;
            entry.LeaseCount--;
            if (entry.LeaseCount > 0)
            {
                return true;
            }

            _cache.Leased.Remove(entry);
            return false;
        }
    }

    /// <summary>
    /// Hands back a connection whose last lease has ended (<see cref="EndLease" />): it returns
    /// to the pool when every lease marked it reusable and it has a key, and closes otherwise.
    /// Transfers waiting to learn whether it multiplexes are woken once it is back in the pool.
    /// </summary>
    /// <param name="entry">The connection.</param>
    /// <param name="events">The events of the transfer handing it back.</param>
    /// <returns>A task that completes when the connection is pooled or closed.</returns>
    internal async ValueTask HandBackAsync(PoolEntry entry, ITransferEvents events)
    {
        MultiplexingNegotiation? negotiation;

        lock (_cache.Gate)
        {
            negotiation = entry.Negotiation;
            entry.Negotiation = null;
        }

        var handingBack = entry.IsShareBarred || entry.Key is null
            ? entry.CloseAsync()
            : ReturnAsync(entry, events);
        Decide(negotiation);
        await handingBack;
    }

    /// <summary>
    /// Records that a transfer handed <paramref name="entry" /> its session, which tells
    /// whether it multiplexes, and wakes the transfers waiting to learn it. A session that carries
    /// one transfer at a time (HTTP/1.x) marks the key as known not to multiplex, so later
    /// transfers to it open their own connections without waiting (CGR-171, ADR-0933). A session whose
    /// limit is not settled yet (<see cref="IConnectionSession.ConcurrentTransferLimitSettled" />, an
    /// HTTP/2 session before the server's SETTINGS) is not shared, and the waiting transfers are woken
    /// only once it settles, so none opens a stream past the server's MAX_CONCURRENT_STREAMS (BL-6234).
    /// </summary>
    /// <param name="entry">The connection now holding a session.</param>
    internal void SessionHeld(PoolEntry entry)
    {
        MultiplexingNegotiation? negotiation;
        var settled = entry.Session!.ConcurrentTransferLimitSettled;
        if (!settled.IsCompleted)
        {
            _ = settled.ContinueWith(_ => SessionHeld(entry), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            return;
        }

        lock (_cache.Gate)
        {
            negotiation = entry.Negotiation;
            entry.Negotiation = null;
            if (negotiation is not null && entry.Session!.ConcurrentTransferLimit is null)
            {
                _cache.KeysKnownNotToMultiplex.Add(negotiation.Key);
            }
        }

        Decide(negotiation);
    }

    /// <summary>Tells whether more than one transfer holds a lease of <paramref name="entry" />.</summary>
    /// <param name="entry">A leased connection.</param>
    /// <returns><see langword="true" /> while another transfer shares it.</returns>
    internal bool IsShared(PoolEntry entry)
    {
        lock (_cache.Gate)
        {
            return entry.LeaseCount > 1;
        }
    }

    private bool MayMultiplex(ConnectTarget target, ConnectResult connect) =>
        connect.ApplicationProtocol == "h2"
            || (!target.IsForwardProxy && target.Proxy is null && (PlainTcpMayMultiplex || connect.ApplicationProtocol is not null || connect.PeerCertificates.Count > 0));

    private bool CanCarry(PoolEntry entry, ConnectionPoolKey key, ConnectTarget target) =>
        key.Equals(entry.Key)
            && entry.ServesIdentityOf(target, ProxyAuthSchemes)
            && MayReuseSessionOf(entry, target)
            && MayReuseVersionOf(entry, key);

    private static bool MayReuseSessionOf(PoolEntry entry, ConnectTarget target) =>
        entry.Session is not { } session || target.AcceptsKeptSession?.Invoke(session) != false;

    private bool MayReuseVersionOf(PoolEntry entry, ConnectionPoolKey key) =>
        key.IsQuic || key.Scheme is not ("http" or "https") || ReusableHttpVersions.HasFlag(entry.HttpVersionSpoken);

    private int? ConcurrentTransferLimitOf(PoolEntry entry, ConnectionPoolKey key, ConnectTarget target) =>
        CanCarry(entry, key, target) && IsShareable(entry) && IsConcurrentTransferLimitSettled(entry)
            ? entry.Session?.ConcurrentTransferLimit
            : null;

    private static bool IsShareable(PoolEntry entry) =>
        !entry.IsShareBarred && !entry.HasReadPeerClose;

    private static bool IsConcurrentTransferLimitSettled(PoolEntry entry) =>
        entry.Session?.ConcurrentTransferLimitSettled.IsCompleted != false;

    private async ValueTask<PoolEntry?> ShareAsync(ConnectionPoolKey? key, ConnectTarget target, CancellationToken cancellationToken)
    {
        if (key is null)
        {
            return null;
        }

        MultiplexingNegotiation? released = null;
        while (true)
        {
            var (shared, fullLeaseCount, negotiation) = FindShareable(key, target);
            released?.ReleaseNext();
            ReportFullLeases(fullLeaseCount, target.Events);

            if (shared is not null || negotiation is null)
            {
                return shared;
            }

            await negotiation.WaitAsync(cancellationToken);
            released = negotiation;
        }
    }

    private static void ReportFullLeases(int? fullLeaseCount, ITransferEvents events)
    {
        if (fullLeaseCount is { } leaseCount)
        {
            events.ReportInfo($"MAX_CONCURRENT_STREAMS reached, skip ({leaseCount})");
        }
    }

    private (PoolEntry? Shared, int? FullLeaseCount, MultiplexingNegotiation? Negotiation) FindShareable(ConnectionPoolKey key, ConnectTarget target)
    {
        lock (_cache.Gate)
        {
            int? fullLeaseCount = null;
            foreach (var entry in _cache.Leased)
            {
                var limit = ConcurrentTransferLimitOf(entry, key, target);
                if (limit > entry.LeaseCount)
                {
                    entry.LeaseCount++;
                    return (entry, null, null);
                }

                fullLeaseCount = limit > 0 ? entry.LeaseCount : fullLeaseCount;
            }

            var negotiation = WaitsForMultiplexing && !_cache.KeysKnownNotToMultiplex.Contains(key) ? _cache.Negotiations.Find(pending => key.Equals(pending.Key)) : null;
            return (null, fullLeaseCount, negotiation);
        }
    }

    private PoolEntry Lease(PoolEntry entry)
    {
        lock (_cache.Gate)
        {
            entry.LeaseCount = 1;
            entry.IsShareBarred |= ForbidReuse;
            if (entry.Key is not null)
            {
                _cache.Leased.Add(entry);
            }
        }

        return entry;
    }

    private MultiplexingNegotiation? StartNegotiation(ConnectionPoolKey? key)
    {
        if (key is null)
        {
            return null;
        }

        var negotiation = new MultiplexingNegotiation(key);
        lock (_cache.Gate)
        {
            _cache.Negotiations.Add(negotiation);
        }

        return negotiation;
    }

    private void KeepNegotiating(PoolEntry entry, MultiplexingNegotiation? negotiation)
    {
        lock (_cache.Gate)
        {
            entry.Negotiation = negotiation;
        }
    }

    private void Decide(MultiplexingNegotiation? negotiation)
    {
        if (negotiation is null)
        {
            return;
        }

        lock (_cache.Gate)
        {
            _cache.Negotiations.Remove(negotiation);
        }

        negotiation.Decide();
    }

    private async ValueTask<PoolEntry?> TakeIdleAsync(ConnectionPoolKey? key, ConnectTarget target)
    {
        if (key is null)
        {
            return null;
        }

        var match = await TakeMatchAsync(key, target);
        while (match is not null && (IsTooOld(match, target.Events) || (!IsRtspKey(key) && IsFoundDead(match, target.Events))))
        {
            await match.CloseAsync();
            match = await TakeMatchAsync(key, target);
        }

        return match;
    }

    private bool IsTooOld(PoolEntry match, ITransferEvents events)
    {
        if (MaximumConnectionLifetime <= TimeSpan.Zero
            || _cache.TimeProvider.GetElapsedTime(match.OpenedAt) <= MaximumConnectionLifetime)
        {
            return false;
        }

        events.ReportInfo($"shutting down connection #{match.ConnectionNumber}");
        return true;
    }

    /// <summary>
    /// Tells whether the key is an RTSP one, whose idle connection curl 8.24.0 never asks whether its peer closed
    /// it: it reuses the connection and the request fails on it (<c>Empty reply from server</c>), measured against
    /// a server that closes after each reply while the same exchange over HTTP reports the connection dead (BL-6916).
    /// </summary>
    private static bool IsRtspKey(ConnectionPoolKey key) => key.Scheme is "rtsp" or "rtsps";

    private bool IsFoundDead(PoolEntry match, ITransferEvents events)
    {
        if (!match.HasReadPeerClose && !match.Connection.HasPeerClosed && !HoldsStrayInput(match))
        {
            return false;
        }

        events.ReportInfo($"Connection {match.ConnectionNumber} seems to be dead, terminating");
        events.ReportInfo($"shutting down connection #{match.ConnectionNumber}");
        return true;
    }

    /// <summary>
    /// Tells whether bytes are waiting on an idle connection that does not multiplex: curl 8.24.0 refuses it
    /// (RFC 9112 section 9.2), the bytes being a stray response or a TLS close notification (BL-6840).
    /// </summary>
    private static bool HoldsStrayInput(PoolEntry match) =>
        match.HttpVersionSpoken == ReusableHttpVersions.Http1 && match.Connection.HasInputPending;

    private async ValueTask<PoolEntry?> TakeMatchAsync(ConnectionPoolKey key, ConnectTarget target)
    {
        List<PoolEntry> expired;
        PoolEntry? match;

        lock (_cache.Gate)
        {
            expired = RemoveExpired();
            match = _cache.Idle.Find(entry => entry.IsAuthenticated && CanCarry(entry, key, target))
                ?? _cache.Idle.Find(entry => CanCarry(entry, key, target));

            if (match is not null)
            {
                _cache.Idle.Remove(match);
            }
        }

        await ConnectionCache.CloseAllAsync(expired);

        return match;
    }

    private bool MustOpenNewConnection(ConnectTarget target) =>
        FreshConnect || (_configuration is IPoolingConfiguration pooling && pooling.RequiresNewConnectionFor(target));

    private async ValueTask<ConnectResult> ConnectThroughPoolAsync(
        ConnectTarget target,
        ConnectionPoolKey? key,
        Func<CancellationToken, ValueTask<ConnectResult>> openAsync,
        bool isQuic,
        CancellationToken cancellationToken)
    {
        if (MustOpenNewConnection(target))
        {
            return await OpenAsync(target, key, openAsync, isQuic, cancellationToken);
        }

        var shared = await ShareAsync(key, target, cancellationToken);
        if (shared is not null)
        {
            new NetworkDiagnosticLog(target.DiagnosticLog).PoolShare(target, shared.ConnectionNumber);
            target.Events.ReportInfo("Multiplexed connection found");
            return Reuse(target, shared);
        }

        var idle = await TakeIdleAsync(key, target);
        new NetworkDiagnosticLog(target.DiagnosticLog).PoolDecision(target, idle?.ConnectionNumber);

        return idle is null
            ? await OpenAsync(target, key, openAsync, isQuic, cancellationToken)
            : Reuse(target, Lease(idle));
    }

    private async ValueTask<ConnectResult> OpenAsync(
        ConnectTarget target,
        ConnectionPoolKey? key,
        Func<CancellationToken, ValueTask<ConnectResult>> openAsync,
        bool isQuic,
        CancellationToken cancellationToken)
    {
        var negotiation = StartNegotiation(key);
        var numbering = _cache.ReserveForOpening();
        numbering.Number = _presetConnectionNumber;
        ConnectResult connect;
        try
        {
            connect = await openAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            Decide(negotiation);
            OfferNumberToCanceledConnect(exception, isQuic, numbering);
            throw;
        }

        if (connect.Connection is null)
        {
            // The number is taken before a waiting transfer is woken, or that one could take it first and the
            // connection it opens would come before the failed one in curl's numbering (BL-7329).
            var failure = isQuic ? connect : NumberedConnectFailure.Of(connect, _cache.NumberOpened(numbering));
            Decide(negotiation);
            return failure;
        }

        var entry = Lease(new PoolEntry(
            key,
            connect.Connection,
            _cache.NumberOpened(numbering),
            connect.LocalEndPoint,
            connect.PeerCertificates,
            connect.UnixSocketPath,
            connect.MappedHost,
            connect.MappedPort)
        {
            TlsSessionPeer = connect.TlsSessionPeer,
            IsProxyAuthenticatedWithNegotiate = IsProxyAuthenticatedWithNegotiate(target, connect, isQuic),
            Session = isQuic ? connect.Connection as IConnectionSession : null,
            Owner = _cache.OpeningOwner,
            OpenedAsHttp2 = OpensAsHttp2(target, connect),
            OpenedAt = _cache.TimeProvider.GetTimestamp(),
        });
        if (!isQuic && MayMultiplex(target, connect))
        {
            KeepNegotiating(entry, negotiation);
        }
        else
        {
            Decide(negotiation);
        }

        return ConnectResult.Connected(
            new PooledConnection(this, entry, target.Events),
            connect.Timings,
            connect.LocalEndPoint,
            connect.ProxyConnectResponseCode,
            connect.PeerCertificates,
            isReused: false,
            entry.ConnectionNumber,
            applicationProtocol: connect.ApplicationProtocol,
            unixSocketPath: entry.UnixSocketPath,
            mappedHost: entry.MappedHost,
            mappedPort: entry.MappedPort,
            connectReplyHeadersStored: connect.ConnectReplyHeadersStored,
            proxyConnectHeaderBytes: connect.ProxyConnectHeaderBytes,
            lastSocketError: connect.LastSocketError)
            .WithReconnectCount(connect.ReconnectCount)
            .WithProxyAuthorizationSent(connect.ProxyAuthorizationSent);
    }

    // A QUIC session's result does not say what its CONNECT-UDP was answered with, so one opened through a proxy
    // that Negotiate may have answered counts as authenticated: at worst another transfer opens its own (ADR-1677).
    private bool IsProxyAuthenticatedWithNegotiate(ConnectTarget target, ConnectResult connect, bool isQuic) =>
        connect.IsProxyAuthenticatedWithNegotiate
            || (isQuic && target.Proxy is not null && (ProxyAuthSchemes & HttpAuthSchemes.Negotiate) != 0);

    // Prior knowledge says HTTP/2 only of a cleartext connection straight to the origin: curl ignores it for a
    // forwarding proxy, and TLS settles its version with ALPN. Any other connection is HTTP/2 once its session says so.
    private bool OpensAsHttp2(ConnectTarget target, ConnectResult connect) =>
        connect.ApplicationProtocol == "h2"
            || (ReusableHttpVersions == ReusableHttpVersions.Http2
                && !target.UseTls && !target.IsForwardProxy && target.Proxy is null && connect.ApplicationProtocol is null);

    // A cancelled TCP connect may be a time limit's, which curl numbers like any failed connect; only the caller
    // knows whether it reports it, so it is handed the means to take the number (BL-6074), the one a --doh-url
    // look-up reserved for this connect when there is one (BL-6076). QUIC as in OpenAsync.
    private void OfferNumberToCanceledConnect(Exception failure, bool isQuic, ConnectionNumberReservation numbering)
    {
        if (failure is OperationCanceledException && !isQuic)
        {
            failure.Data[ConnectCancellationKeys.ConnectionNumberTaker] = (Func<long>)(() => _cache.NumberOpened(numbering));
        }
    }

    private ConnectResult Reuse(ConnectTarget target, PoolEntry entry)
    {
        target.Events.ReportConnectionReused(new ConnectionReusedEvent
        {
            Scheme = target.PoolScheme!,
            IsProxy = target.IsForwardProxy || target.Proxy is not null,
            HostName = target.Proxy?.Host ?? target.Host,
            Port = target.Proxy?.Port ?? target.Port,
            ConnectionNumber = entry.ConnectionNumber,
        });

        return ConnectResult.Connected(
            new PooledConnection(this, entry, target.Events),
            timings: null,
            entry.LocalEndPoint,
            proxyConnectResponseCode: 0,
            entry.PeerCertificates,
            isReused: true,
            entry.ConnectionNumber,
            unixSocketPath: entry.UnixSocketPath,
            mappedHost: entry.MappedHost,
            mappedPort: entry.MappedPort);
    }

    private List<PoolEntry> RemoveExpired()
    {
        var expired = _cache.Idle.FindAll(entry => _cache.TimeProvider.GetElapsedTime(entry.IdleSince) > MaximumIdleTime);
        _cache.Idle.RemoveAll(expired.Contains);

        return expired;
    }

    private PoolEntry RemoveOldest()
    {
        var oldest = _cache.Idle[0];
        _cache.Idle.RemoveAt(0);

        return oldest;
    }
}

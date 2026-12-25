using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The connections one run keeps for reuse, shared by every <see cref="PoolingConnector" />
/// over it: the idle ones, the ones in use, the ones being opened that may yet multiplex, and
/// the next connection number, as curl 8.21.0's one connection cache serves every
/// <c>-:</c>/<c>--next</c> option group of a command line (ADR-0285, BL-754).
/// </summary>
/// <param name="timeProvider">Measures how long each connection has been idle.</param>
public sealed class ConnectionCache(TimeProvider timeProvider) : IAsyncDisposable, IConnectionNumbers
{
    private readonly AsyncLocal<ConnectionNumberReservation?> _openingNumber = new();
    private long _nextConnectionNumber;

    /// <summary>Gets the lock every change to the cache is made under.</summary>
    internal Lock Gate { get; } = new();

    /// <summary>Gets the idle connections, oldest first.</summary>
    internal List<PoolEntry> Idle { get; } = [];

    /// <summary>Gets the connections with a key that transfers hold leases of.</summary>
    internal List<PoolEntry> Leased { get; } = [];

    /// <summary>Gets the connections being opened, or opened, that may yet multiplex.</summary>
    internal List<MultiplexingNegotiation> Negotiations { get; } = [];

    /// <summary>
    /// Gets the keys whose first connection turned out to carry one transfer at a time, for which
    /// no transfer waits for a connection being opened any more, as curl 8.22.0 opens the waiting
    /// transfers of a host side by side once its first connection showed HTTP/1.1 (CGR-171, ADR-0933).
    /// </summary>
    internal HashSet<ConnectionPoolKey> KeysKnownNotToMultiplex { get; } = [];

    /// <summary>
    /// Gets or sets the most idle connections <see cref="PoolingConnector" /> keeps when a transfer hands one back,
    /// across all keys: <see cref="PoolingConnector.MaximumIdleConnections" /> for a handle that pools alone, as
    /// <c>CURLOPT_MAXCONNECTS</c>'s default does, and <see cref="int.MaxValue" /> for a multi handle's cache, whose
    /// own size (<c>CURLMOPT_MAXCONNECTS</c>, <see cref="CloseIdleBeyondAsync(long)" />) is the only bound, as libcurl 8.23.0's
    /// <c>cpool_conn_now_idle</c> takes it from the multi handle and never from the easy handle (BL-6543). Read and written
    /// under <see cref="Gate" />, or before the cache is shared.
    /// </summary>
    public int IdleConnectionLimit { get; set; } = PoolingConnector.MaximumIdleConnections;
    /// <summary>Gets the clock idle times are measured on.</summary>
    internal TimeProvider TimeProvider { get; } = timeProvider;

    /// <summary>
    /// Gets a value indicating whether <see cref="DisposeAsync" /> has run, after which a
    /// returned connection is closed instead of kept. Read and written under <see cref="Gate" />.
    /// </summary>
    internal bool IsDisposed { get; private set; }

    /// <summary>
    /// Closes every idle connection without reporting anything; a connection returned
    /// afterwards is closed instead of kept.
    /// </summary>
    /// <returns>A task that completes when every idle connection is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        List<PoolEntry> closing;

        lock (Gate)
        {
            IsDisposed = true;
            closing = [.. Idle];
            Idle.Clear();
        }

        await CloseAllAsync(closing);
    }

    /// <summary>
    /// Closes every idle connection, as libcurl's <c>CURLMNWC_CLEAR_CONNS</c> does when the network
    /// changed: they leave the cache before this returns its task, so no later transfer reuses one. The
    /// cache stays open, and a connection in use is kept when it is handed back, as before.
    /// </summary>
    /// <returns>A task that completes when every idle connection is closed.</returns>
    public async ValueTask CloseIdleAsync()
    {
        List<PoolEntry> closing;

        lock (Gate)
        {
            closing = [.. Idle];
            Idle.Clear();
        }

        await CloseAllAsync(closing);
    }

    /// <summary>
    /// Closes the oldest idle connections until no more than <paramref name="keep" /> connections, idle and
    /// in use, remain or none is idle, as libcurl's connection pool closes its oldest idle connection while
    /// it holds more than <c>CURLMOPT_MAXCONNECTS</c> (BL-2468). A connection in use is never closed; the ones
    /// closed leave the cache before this returns its task.
    /// </summary>
    /// <param name="keep">The most connections to keep; 0 or less closes every idle one.</param>
    /// <returns>A task that completes when every connection beyond the cap is closed.</returns>
    public ValueTask CloseIdleBeyondAsync(long keep) => CloseIdleBeyondAsync(keep, TimeSpan.Zero);

    /// <summary>
    /// Closes the oldest idle connections until no more than <paramref name="keep" /> connections, idle and in use,
    /// remain or none is idle, but never one that has been idle for less than <paramref name="minimumIdleAge" />, as
    /// libcurl 8.23.0's <c>cpool_conn_now_idle</c> closes only a connection idle for its <c>min_age_ms</c> (one second)
    /// when it sizes the pool from the attached transfers. A connection in use is never closed; the ones closed leave
    /// the cache before this returns its task.
    /// </summary>
    /// <param name="keep">The most connections to keep; 0 or less closes every idle one old enough.</param>
    /// <param name="minimumIdleAge">The least time a connection has been idle to be closed; zero for any.</param>
    /// <returns>A task that completes when every connection beyond the cap that may be closed is closed.</returns>
    public async ValueTask CloseIdleBeyondAsync(long keep, TimeSpan minimumIdleAge)
    {
        List<PoolEntry> closing;

        lock (Gate)
        {
            long excess = Idle.Count + Leased.Count - Math.Max(keep, 0);
            int closable = 0;
            while (closable < excess && closable < Idle.Count && TimeProvider.GetElapsedTime(Idle[closable].IdleSince) >= minimumIdleAge)
            {
                closable++;
            }

            closing = Idle.GetRange(0, closable);
            Idle.RemoveRange(0, closable);
        }

        await CloseAllAsync(closing);
    }

    /// <summary>
    /// Makes room for a transfer to <paramref name="host" /> and <paramref name="port" /> under a limit of
    /// <paramref name="limit" /> connections: unless an idle connection to that host and port waits to be reused,
    /// closes the oldest idle connections until fewer than <paramref name="limit" />, idle and in use, remain, as
    /// libcurl 8.22.0's <c>Curl_cpool_check_limits</c> closes its oldest idle connection under
    /// <c>CURLMOPT_MAX_TOTAL_CONNECTIONS</c> (CGR-150). A connection in use is never closed; the ones closed leave the
    /// cache before this returns its task.
    /// </summary>
    /// <param name="limit">The most connections open at once.</param>
    /// <param name="host">The host the transfer connects to, compared ignoring case.</param>
    /// <param name="port">The port the transfer connects to.</param>
    /// <returns>A task that completes when every connection closed for room is closed.</returns>
    public async ValueTask CloseIdleToMakeRoomAsync(long limit, string host, int port)
    {
        List<PoolEntry> closing;

        lock (Gate)
        {
            bool reusable = Idle.Exists(entry => entry.Key!.Port == port && string.Equals(entry.Key.Host, host, StringComparison.OrdinalIgnoreCase));
            long excess = reusable ? 0 : Idle.Count + Leased.Count - Math.Max(limit - 1, 0);
            closing = Idle.GetRange(0, (int)Math.Clamp(excess, 0, Idle.Count));
            Idle.RemoveRange(0, closing.Count);
        }

        await CloseAllAsync(closing);
    }

    /// <summary>
    /// Gets or sets the owner each connection opened from here on, in this asynchronous flow only, belongs to, which
    /// <see cref="CloseIdleOwnedByAsync" /> closes; <see langword="null" />, the default, for none. A value set inside an
    /// <see langword="async" /> method reaches the connects it awaits and is undone when it returns, as an
    /// <see cref="AsyncLocal{T}" />'s is.
    /// </summary>
    public object? OpeningOwner
    {
        get => _openingOwner.Value;
        set => _openingOwner.Value = value;
    }

    private readonly AsyncLocal<object?> _openingOwner = new();

    /// <summary>
    /// Closes the idle connections opened while <see cref="OpeningOwner" /> was <paramref name="owner" />, as libcurl's
    /// <c>curl_easy_cleanup</c> closes the connections in the handle's own cache (upstream
    /// test661, BL-2629). A connection in use is never closed; the ones closed leave the cache before this returns its task.
    /// </summary>
    /// <param name="owner">The owner whose connections close.</param>
    /// <returns>A task that completes when every one of them that was idle is closed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner" /> is <see langword="null" />.</exception>
    public async ValueTask CloseIdleOwnedByAsync(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        List<PoolEntry> closing;

        lock (Gate)
        {
            closing = Idle.FindAll(entry => ReferenceEquals(entry.Owner, owner));
            Idle.RemoveAll(closing.Contains);
        }

        await CloseAllAsync(closing);
    }

    /// <summary>Gets the number the next connection will take, without taking it.</summary>
    internal long NextConnectionNumber => Interlocked.Read(ref _nextConnectionNumber);

    /// <summary>
    /// Takes the next connection number, from <c>0</c> across the whole run, whether a TCP
    /// connection, a TFTP channel or a <c>file://</c> transfer takes it (ADR-0109, BL-977).
    /// </summary>
    /// <returns>The number.</returns>
    public long NumberNextConnection() => Interlocked.Increment(ref _nextConnectionNumber) - 1;

    /// <summary>
    /// Takes the next connection number for a connection opened on behalf of one still being opened,
    /// a <c>--doh-url</c> connection, once that one, which a <see cref="PoolingConnector" /> is opening
    /// in this flow, holds its own, which it takes first when it has none: curl numbers a connection
    /// before it resolves its host (ADR-1463).
    /// </summary>
    /// <returns>The sub-transfer connection's number.</returns>
    public long NumberSubTransferConnection()
    {
        if (_openingNumber.Value is { } opening)
        {
            opening.Number ??= NumberNextConnection();
        }

        return NumberNextConnection();
    }

    /// <summary>Starts the numbering of a connection about to be opened in this flow, holding no number yet.</summary>
    /// <returns>The reservation <see cref="NumberOpened" /> reads once the open has ended.</returns>
    internal ConnectionNumberReservation ReserveForOpening() => _openingNumber.Value = new ConnectionNumberReservation();

    /// <summary>Gives a connection whose open has ended its number: the one it took early, else the next.</summary>
    /// <param name="opening">The connection's reservation.</param>
    /// <returns>The number.</returns>
    internal long NumberOpened(ConnectionNumberReservation opening) => opening.Number ?? NumberNextConnection();

    /// <summary>Closes each of <paramref name="entries" /> in turn.</summary>
    /// <param name="entries">The connections to close.</param>
    /// <returns>A task that completes when every one is closed.</returns>
    internal static async ValueTask CloseAllAsync(List<PoolEntry> entries)
    {
        foreach (var entry in entries)
        {
            await entry.CloseAsync();
        }
    }
}

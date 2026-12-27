using System.Collections;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Holds one HTTP transfer to curl's two time limits on the transfer's
/// <see cref="ITransferContext.TimeProvider" />: <c>-m</c>/<c>--max-time</c> for the whole
/// transfer, and <c>--connect-timeout</c> (300 seconds when not given, or given as 0) for each
/// connect within it. <c>-m 0</c>, like no <c>-m</c>, sets no limit. <c>-m</c> is measured
/// from <see cref="ITransferContext.OperationStarted" />, so a redirect chain shares one
/// limit, or from the moment the deadline is created when that is not set, and passes only
/// once the whole of it has passed on that clock; the connect
/// timeout always from the moment the deadline is created. A limit that passes cancels
/// <see cref="Token" /> (or the connect's token), which the handler turns into exit 28 with
/// the message curl 8.21.0 prints (measured, BL-174 Notes).
/// </summary>
internal sealed class HttpTransferDeadline : IDisposable
{
    /// <summary>
    /// The connect timeout when <c>--connect-timeout</c> is not given: curl's
    /// <c>DEFAULT_CONNECT_TIMEOUT</c> of 300 seconds.
    /// </summary>
    internal static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(300);

    // The longest wait a .NET timer takes, about 49.7 days; a longer -m is waited for in several.
    private static readonly TimeSpan LongestTimerWait = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    private readonly Lock maxTimeTimerGate = new();

    private readonly TimeProvider timeProvider;

    private readonly long startedAt;

    private readonly long operationStartedAt;

    private readonly CancellationToken transferCancellation;

    private readonly TimeSpan connectTimeout;

    private readonly TimeSpan? maxTime;

    // Never disposed: it holds no timer or handle, and the -m timer's callback may cancel it while Dispose runs.
    private readonly CancellationTokenSource? maxTimeElapsed;

    private readonly CancellationTokenSource transfer;

    private ITimer? maxTimeTimer;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpTransferDeadline" /> class, starting
    /// the clock now.
    /// </summary>
    /// <param name="context">The transfer whose limits, clock and cancellation are used.</param>
    internal HttpTransferDeadline(ITransferContext context)
    {
        timeProvider = context.TimeProvider;
        startedAt = timeProvider.GetTimestamp();
        operationStartedAt = context.OperationStarted ?? startedAt;
        transferCancellation = context.CancellationToken;
        connectTimeout = PositiveOrNull(context.ConnectTimeout) ?? DefaultConnectTimeout;
        maxTime = PositiveOrNull(context.MaxTime);
        maxTimeElapsed = maxTime is null ? null : new CancellationTokenSource();
        transfer = LinkTransferAndMaxTime();
        StartMaxTime();
    }

    private CancellationTokenSource LinkTransferAndMaxTime() => maxTimeElapsed is null
        ? CancellationTokenSource.CreateLinkedTokenSource(transferCancellation)
        : CancellationTokenSource.CreateLinkedTokenSource(transferCancellation, maxTimeElapsed.Token);

    private void StartMaxTime()
    {
        if (maxTime is { } limit)
        {
            CancelMaxTimeOrWait(limit - timeProvider.GetElapsedTime(operationStartedAt, startedAt));
        }
    }

    /// <summary>
    /// Gives a limit that is set and above zero, or <see langword="null" /> for one that is
    /// not set or is zero or less, which curl takes as no limit.
    /// </summary>
    private static TimeSpan? PositiveOrNull(TimeSpan? limit) =>
        limit > TimeSpan.Zero ? limit : null;

    /// <summary>
    /// Gets the token that cancels the transfer: when the transfer is cancelled, or when
    /// <c>-m</c> passes.
    /// </summary>
    internal CancellationToken Token => transfer.Token;

    /// <summary>
    /// Gets a value indicating whether a cancelled read, write or connect was ended by a time
    /// limit: true unless the transfer itself was cancelled, the only other thing that cancels
    /// <see cref="Token" />, and true even then once <c>-m</c> has passed on the clock, so the
    /// runner's <c>-m</c> watchdog, which cancels the transfer at the same instant, cannot take
    /// the handler's measured message from it (ADR-0117, Decision 4).
    /// </summary>
    internal bool EndedByLimit => !transferCancellation.IsCancellationRequested || MaxTimePassed;

    /// <summary>Gets a value indicating whether <c>-m</c> is set and has passed on the clock.</summary>
    private bool MaxTimePassed => maxTime is { } limit && timeProvider.GetElapsedTime(operationStartedAt) >= limit;

    /// <summary>
    /// Gets how many whole milliseconds have passed since the deadline was created, as the
    /// connect timeout message prints it: curl counts it from the start of this request.
    /// </summary>
    internal long ElapsedMilliseconds => (long)timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;

    /// <summary>
    /// Gets how many whole milliseconds have passed since the operation started, as the
    /// operation timeout message prints it: curl counts it from the first request of a
    /// redirect chain (measured, BL-299 Notes).
    /// </summary>
    internal long OperationElapsedMilliseconds => (long)timeProvider.GetElapsedTime(operationStartedAt).TotalMilliseconds;

    /// <summary>
    /// Connects through <paramref name="connector" />, ending the connect with exit 28 when the
    /// connect timeout or <c>-m</c> passes first. A connector that returns its own exit 28 result,
    /// or the exit 55 of a handshake that expired inside a CONNECT-UDP tunnel (BL-7422, ADR-1987),
    /// has reported it, so that result is returned; otherwise the failure is curl's
    /// <c>Connection timeout after N ms</c> when the connect timeout ended it, <c>Connection timed out after N milliseconds</c> when <c>-m</c> did, or <c>Resolving timed out after N
    /// milliseconds</c> when the connector says the name was still being resolved, N counted from
    /// the start of this request, also reported once on the target's events as a <c>-v</c> line,
    /// with the connection number the connector offers (<see cref="ConnectCancellationKeys" />,
    /// ADR-1460, ADR-1462).
    /// </summary>
    /// <param name="connector">The connector to open the connection with.</param>
    /// <param name="target">What to connect to.</param>
    /// <param name="abandoned">
    /// Cancels this connect alone, when a racing connect has won (ADR-0144 section 4); the
    /// connect then ends as the exit 28 failure, which the race discards, and no line is reported.
    /// </param>
    /// <param name="firstAttempt">
    /// The attempt of a race this one follows, whose connect timeout it shares, or <see langword="null" /> when it
    /// comes first (ADR-1852).
    /// </param>
    /// <returns>The connector's result, or the exit 28 failure.</returns>
    /// <exception cref="OperationCanceledException">The transfer was cancelled.</exception>
    internal ValueTask<ConnectResult> ConnectAsync(IConnector connector, ConnectTarget target, CancellationToken abandoned = default, FirstRaceAttempt? firstAttempt = null) =>
        WithinConnectTimeoutAsync(token => connector.ConnectAsync(target, token), target.Events, abandoned, firstAttempt);

    /// <summary>The attempt of an <c>--http3</c> race that started first.</summary>
    /// <param name="Connect">The attempt.</param>
    /// <param name="Started">When it started, a timestamp of the transfer's clock.</param>
    internal sealed record FirstRaceAttempt(Task Connect, long Started);

    /// <summary>Gives the transfer's clock's timestamp now, for a <see cref="FirstRaceAttempt" />.</summary>
    internal long Timestamp => timeProvider.GetTimestamp();

    /// <summary>
    /// Connects over QUIC through <paramref name="connector" />
    /// as the session <c>openSession</c> builds over it, which the connector may share with other
    /// transfers (<see cref="IConnector.ConnectMultiplexedSessionAsync" />, BL-735), under the same limits as
    /// <see cref="ConnectAsync" /> and with the same exit 28 failure (ADR-0144 section 7).
    /// </summary>
    /// <param name="connector">The connector to open the connection with.</param>
    /// <param name="target">What to connect to.</param>
    /// <param name="abandoned">
    /// Cancels this connect alone, when a racing connect has won (ADR-0144 section 4); the
    /// connect then ends as the exit 28 failure, which the race discards.
    /// </param>
    /// <param name="openSession">Builds the session over a new QUIC connection.</param>
    /// <param name="firstAttempt">As for <see cref="ConnectAsync" />.</param>
    /// <returns>The connector's result, or the exit 28 failure.</returns>
    /// <exception cref="OperationCanceledException">The transfer was cancelled.</exception>
    internal ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(
        IConnector connector,
        ConnectTarget target,
        Func<IMultiplexedConnection, IConnection> openSession,
        CancellationToken abandoned = default,
        FirstRaceAttempt? firstAttempt = null) =>
        WithinConnectTimeoutAsync(
            token => connector.ConnectMultiplexedSessionAsync(target, openSession, token),
            target.Events,
            abandoned,
            firstAttempt);

    private async ValueTask<ConnectResult> WithinConnectTimeoutAsync(
        Func<CancellationToken, ValueTask<ConnectResult>> connectAsync,
        ITransferEvents events,
        CancellationToken abandoned,
        FirstRaceAttempt? firstAttempt)
    {
        using CancellationTokenSource connectElapsed = firstAttempt is null ? new(connectTimeout, timeProvider) : new();
        using CancellationTokenSource connect = CancellationTokenSource.CreateLinkedTokenSource(Token, connectElapsed.Token, abandoned);
        Task<ConnectResult> connecting = connectAsync(connect.Token).AsTask();
        Task<ConnectResult> ended = firstAttempt is null || connecting.IsCompleted
            ? UntilTheLimitAsync(connecting, connectElapsed, events, abandoned)
            : UntilTheRacesLimitAsync(connecting, connectElapsed, events, abandoned, firstAttempt);
        await ((Task)ended).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!connecting.IsCompleted)
        {
            // Told here, since leaving disposes its token, after which the cancellation that ended the wait may never reach it.
            await connect.CancelAsync().ConfigureAwait(false);
        }

        return await ended.ConfigureAwait(false);
    }

    private async Task<ConnectResult> UntilTheRacesLimitAsync(
        Task<ConnectResult> connecting,
        CancellationTokenSource connectElapsed,
        ITransferEvents events,
        CancellationToken abandoned,
        FirstRaceAttempt firstAttempt)
    {
        using CancellationTokenSource connectEnded = new();
        Task limitWait = CancelAtTheRacesLimitAsync(connectElapsed, firstAttempt, connectEnded.Token);
        Task<ConnectResult> ended = UntilTheLimitAsync(connecting, connectElapsed, events, abandoned);
        await ((Task)ended).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await connectEnded.CancelAsync().ConfigureAwait(false);
        await limitWait.ConfigureAwait(false);
        return await ended.ConfigureAwait(false);
    }

    private async Task<ConnectResult> UntilTheLimitAsync(
        Task<ConnectResult> connecting,
        CancellationTokenSource connectElapsed,
        ITransferEvents events,
        CancellationToken abandoned)
    {
        bool isHandedOver = false;
        try
        {
            // WaitAsync ends the wait at the limit even when the connector does not honour its token (BL-5660).
            // An abandoned connect (its own token) is awaited here until it ends, so the race disposes what it opens.
            // At the limit, or when the transfer is cancelled, the connect is left running: DisposeLateConnectionAsync
            // disposes the connection it may still open and observes its fault.
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(Token, connectElapsed.Token);
            ConnectResult result = await connecting.WaitAsync(limit.Token).ConfigureAwait(false);
            isHandedOver = true;
            return result;
        }
        catch (OperationCanceledException) when (EndedByLimit)
        {
            (ConnectResult? timedOutByConnector, ConnectTimings? timings, IDictionary? carried) =
                await WhatTheEndedConnectLeftAsync(connecting).ConfigureAwait(false);
            return timedOutByConnector ?? TimedOut(timings, carried, events, abandoned.IsCancellationRequested, connectElapsed.IsCancellationRequested);
        }
        finally
        {
            if (!isHandedOver)
            {
                _ = DisposeLateConnectionAsync(connecting);
            }
        }
    }

    // --connect-timeout bounds a whole race, as curl's does (measured with 8.24.0: both attempts end 1005 ms into a
    // --connect-timeout 1), so the second attempt gets what the first left. It is ended after the first, whose lines
    // curl writes first and whose message is the error.
    private async Task CancelAtTheRacesLimitAsync(CancellationTokenSource connectElapsed, FirstRaceAttempt firstAttempt, CancellationToken connectEnded)
    {
        long ticksLeft = (connectTimeout - timeProvider.GetElapsedTime(firstAttempt.Started)).Ticks;
        await Task.Delay(TimeSpan.FromTicks(Math.Max(0, ticksLeft)), timeProvider, connectEnded).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await firstAttempt.Connect.WaitAsync(connectEnded).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!connectEnded.IsCancellationRequested)
        {
            await connectElapsed.CancelAsync().ConfigureAwait(false);
        }
    }

    // The exit 28 failure for a connect the connector did not report. An abandoned connect lost a race, so it gets
    // no -v line and takes no connection number.
    // The connect timeout ending it before the TCP connection opened prints curl 8.24.0's "Connection timeout after N ms"; -m, or the connect timeout ending a handshake over an open connection, prints "Connection timed out after N milliseconds".
    private ConnectResult TimedOut(ConnectTimings? timings, IDictionary? carried, ITransferEvents events, bool isAbandoned, bool endedByConnectTimeout)
    {
        string message = TimedOutMessage(carried, endedByConnectTimeout);

        long connectionNumber = 0;
        if (!isAbandoned)
        {
            events.ReportInfo(message);
            connectionNumber = TakeConnectionNumber(carried);
        }

        return ConnectResult.Failed(CurlExitCode.OperationTimedOut, message, timings, connectionNumber);
    }

    private string TimedOutMessage(IDictionary? carried, bool endedByConnectTimeout) =>
        carried?[ConnectCancellationKeys.ArrivedWhileResolving] is true
            ? HttpTransferMessages.ResolvingTimedOut(ElapsedMilliseconds)
            : endedByConnectTimeout && !IsTcpConnected(carried)
                ? HttpTransferMessages.ConnectionTimeout(ElapsedMilliseconds)
                : HttpTransferMessages.ConnectionTimedOut(ElapsedMilliseconds);
    // curl prints "Connection timeout after N ms" only while the TCP connect is pending; once the connection is open, as in a TLS handshake, it is "Connection timed out after N milliseconds" (BL-6861).
    private static bool IsTcpConnected(IDictionary? carried) =>
        carried?[ConnectResult.TcpConnectedOnCancellationKey] is ConnectResult { IsTcpConnectedBeforeFailure: true };

    private static long TakeConnectionNumber(IDictionary? carried) =>
        carried?[ConnectCancellationKeys.ConnectionNumberTaker] is Func<long> take ? take() : 0;

    /// <summary>
    /// What the connect the limit ended left behind: the connector's own exit 28 result, whose message it has already
    /// reported, so the <c>-v</c> line and <c>curl: (28)</c> carry one N (ADR-1460); else the timings it took before
    /// the limit, so the failure still reports the name lookup it did (STD-145), and what its cancellation carried
    /// under <see cref="ConnectCancellationKeys" />.
    /// A connector that honours its token finishes within <see cref="ConnectorUnwindGrace" />; one that does not leaves nothing.
    /// </summary>
    private static async ValueTask<(ConnectResult? TimedOutByConnector, ConnectTimings? Timings, IDictionary? Carried)> WhatTheEndedConnectLeftAsync(Task<ConnectResult> connecting)
    {
        // Real time on purpose: the limit has passed on the transfer's clock already, and this only waits for the connector's cancellation to unwind.
        await Task.WhenAny(connecting, Task.Delay(ConnectorUnwindGrace, TimeProvider.System)).ConfigureAwait(false);
        if (!connecting.IsCompleted)
        {
            return default;
        }

        try
        {
            ConnectResult ended = await connecting.ConfigureAwait(false);
            return (IsTheConnectorsOwnEnding(ended) ? ended : null, ended.Timings, null);
        }
        catch (OperationCanceledException canceled)
        {
            return (null, canceled.Data[ConnectTimings.CarriedOnCancellationKey] as ConnectTimings, canceled.Data);
        }
        catch (Exception)
        {
            return default;
        }
    }

    // ngtcp2's handshake expiry, which a connector gives with exit 55 only inside a CONNECT-UDP tunnel: there curl 8.24.0 ends
    // with it at --connect-timeout too, where a direct connect ends with exit 28 (measured, BL-7422).
    private const string TunnelHandshakeExpired = "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT";

    private static bool IsTheConnectorsOwnEnding(ConnectResult ended) =>
        ended.ExitCode == CurlExitCode.OperationTimedOut
        || (ended.ExitCode == CurlExitCode.SendError && ended.ErrorMessage == TunnelHandshakeExpired);

    private static readonly TimeSpan ConnectorUnwindGrace = TimeSpan.FromMilliseconds(100);

    internal static async Task DisposeLateConnectionAsync(Task<ConnectResult> connecting)
    {
        try
        {
            ConnectResult late = await connecting.ConfigureAwait(false);
            if (late.Connection is not null)
            {
                await late.Connection.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // The transfer already ended as exit 28; a late fault has nobody to report to.
        }
    }

    // Ends -m when none of it is left, else sets the timer for what is. A timer may fire a few milliseconds early,
    // which would end the transfer with a %{time_total} under -m, so one that does is set again, as the engine's
    // -m watchdog's is (STD-231, ADR-1470). The wait is whole milliseconds, rounded up, as a .NET timer drops a part.
    private void CancelMaxTimeOrWait(TimeSpan left)
    {
        if (left <= TimeSpan.Zero)
        {
            maxTimeElapsed!.Cancel();
            return;
        }

        TimeSpan wait = TimeSpan.FromMilliseconds(Math.Min(Math.Ceiling(left.TotalMilliseconds), LongestTimerWait.TotalMilliseconds));
        lock (maxTimeTimerGate)
        {
            if (maxTimeTimer is { } timer)
            {
                timer.Change(wait, Timeout.InfiniteTimeSpan);
            }
            else
            {
                maxTimeTimer = timeProvider.CreateTimer(_ => CancelMaxTimeOrWait(maxTime!.Value - timeProvider.GetElapsedTime(operationStartedAt)), null, wait, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        transfer.Dispose();
        maxTimeTimer?.Dispose();
    }
}

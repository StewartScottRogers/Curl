using System.Net;
using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Quic;

/// <summary>
/// A QUIC connection whose handshake is complete, carried over a datagram channel and
/// offered through the multiplexed-connection contract HTTP/3 uses (ADR-0144, BL-721). One
/// loop owns the channel: it sends what the connection has queued, receives the server's
/// datagrams and runs the loss detection timer, and wakes whenever a stream is written,
/// read or aborted so what that queued goes out, and runs the idle timer (keep-alive PING, idle timeout). Over an
/// <see cref="IPathCheckingDatagramChannel" /> it also has the path checked and sends a PING each time nothing has
/// arrived for the channel's quiet time (ADR-1886). Readers, writers and openers never touch
/// the channel; they change the <see cref="QuicClientConnectionState" />'s streams under one lock
/// and wait for the loop to report that something arrived.
/// </summary>
public sealed class QuicConnection : IMultiplexedConnection, IDatagramCarryingConnection, IPeerBidirectionalStreamAccepting
{
    private const int ReceiveBufferLength = (int)QuicTransportParameters.DefaultMaxUdpPayloadSize;

    private readonly QuicClientConnectionState state;

    private readonly IDatagramChannel channel;

    private readonly TimeProvider timeProvider;

    private readonly IPathCheckingDatagramChannel? pathChecking;

    // When a datagram last arrived from the server or the path was last checked; only the loop touches it.
    private long quietSince;

    private readonly Lock gate = new();

    private readonly CancellationTokenSource stop = new();

    private readonly Task loop;

    // Datagrams taken from the state and not yet sent: only the loop touches them, and CloseAsync once it has stopped.
    private readonly Queue<byte[]> unsent = new();

    private CancellationTokenSource wake = new();

    private TaskCompletionSource changed = NewSignal();

    private MultiplexedConnectionFailedException? failure;

    // Whether the server's CONNECTION_CLOSE ended the connection: curl's draining period then reports ERR_DRAINING.
    private bool isServerClose;

    private bool closed;

    /// <summary>Initializes a new instance of the <see cref="QuicConnection" /> class and starts the loop that carries it.</summary>
    /// <param name="handshake">The handshake, complete, which the connection now owns and disposes.</param>
    /// <param name="channel">The channel the handshake ran over, which the connection now owns and disposes.</param>
    /// <param name="timeProvider">The clock the handshake runs on, for the loss detection timer and pacing.</param>
    /// <exception cref="ArgumentException">The handshake is not complete.</exception>
    public QuicConnection(QuicClientConnectionState handshake, IDatagramChannel channel, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(handshake);
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (!handshake.IsComplete || handshake.Failure is not null)
        {
            throw new ArgumentException("Only a QUIC handshake that has completed can carry a connection.", nameof(handshake));
        }

        this.state = handshake;
        this.channel = channel;
        this.timeProvider = timeProvider;
        pathChecking = channel as IPathCheckingDatagramChannel;
        quietSince = timeProvider.GetTimestamp();
        loop = RunAsync();
    }

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => channel.ServerEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => channel.LocalEndPoint;

    /// <inheritdoc />
    public string ApplicationProtocol => state.Tls.ApplicationProtocol!;

    /// <inheritdoc />
    public long? BidirectionalStreamLimit => (long)state.Streams.ClientBidirectionalStreamLimit;

    /// <inheritdoc />
    public TimeSpan? PeerIdleTimeout => state.ServerTransportParameters!.MaxIdleTimeout is var milliseconds and > 0
        ? TimeSpan.FromMilliseconds(milliseconds)
        : null;

    /// <inheritdoc />
    public ValueTask<IMultiplexedStream> OpenBidirectionalStreamAsync(CancellationToken cancellationToken) =>
        WaitForStreamAsync(streams => streams.OpenBidirectional(), cancellationToken);

    /// <inheritdoc />
    public ValueTask<IMultiplexedStream> OpenUnidirectionalStreamAsync(CancellationToken cancellationToken) =>
        WaitForStreamAsync(streams => streams.OpenUnidirectional(), cancellationToken);

    /// <inheritdoc />
    public ValueTask<IMultiplexedStream> AcceptUnidirectionalStreamAsync(CancellationToken cancellationToken) =>
        WaitForStreamAsync(streams => streams.AcceptUnidirectional(), cancellationToken);

    /// <inheritdoc />
    public ValueTask<IMultiplexedStream> AcceptBidirectionalStreamAsync(CancellationToken cancellationToken) =>
        WaitForStreamAsync(streams => streams.AcceptBidirectional(), cancellationToken);

    /// <inheritdoc />
    public int MaxDatagramPayloadLength
    {
        get
        {
            lock (gate)
            {
                return state.MaxDatagramPayloadLength;
            }
        }
    }

    /// <inheritdoc />
    public ValueTask SendDatagramAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Change(() => state.SendDatagram(datagram));
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<ReadOnlyMemory<byte>> ReceiveDatagramAsync(CancellationToken cancellationToken) =>
        WaitForAsync(state.TakeReceivedDatagram, cancellationToken);

    /// <summary>
    /// Stops the loop, sends what it had not sent yet - a stream's last bytes and FIN among it - and then
    /// CONNECTION_CLOSE, so a write that completed before the close reaches the peer ahead of it. A connection
    /// that has failed sends nothing, and a send the channel fails ends the sending without an exception.
    /// </summary>
    /// <param name="applicationErrorCode">The application error CONNECTION_CLOSE carries.</param>
    /// <param name="cancellationToken">Cancels the sends.</param>
    /// <returns>A task that completes when the datagrams are sent.</returns>
    public async ValueTask CloseAsync(long applicationErrorCode, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            closed = true;
        }

        await stop.CancelAsync().ConfigureAwait(false);
        await loop.ConfigureAwait(false);
        Signal();
        await SendClosingAsync(channel, TakeClosingDatagrams((ulong)applicationErrorCode), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends <paramref name="datagrams" />, the last of a connection or a handshake, until the channel fails one: then the path
    /// is lost, as a proxy's UDP tunnel that ended first is, and nobody is left to tell (BL-7612).
    /// </summary>
    internal static async Task SendClosingAsync(IDatagramChannel channel, IReadOnlyList<byte[]> datagrams, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var datagram in datagrams)
            {
                await channel.SendAsync(datagram, channel.ServerEndPoint, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or SocketException)
        {
            // What the connection gave before it ended stands.
        }
    }

    // What the stopped loop had taken and not sent, then what is still queued, then the close, in
    // packets of its own: CONNECTION_CLOSE would otherwise go ahead of the queued stream frames.
    private IReadOnlyList<byte[]> TakeClosingDatagrams(ulong applicationErrorCode)
    {
        lock (gate)
        {
            return failure is null
                ? [.. unsent, .. state.TakeDatagramsToSend(), .. state.CloseWithApplicationError(applicationErrorCode)]
                : [];
        }
    }

    /// <summary>Closes the connection with application error 0 unless <see cref="CloseAsync" /> already has, then disposes the connection state and the channel.</summary>
    /// <returns>A task that completes when everything is released.</returns>
    public async ValueTask DisposeAsync()
    {
        bool open;
        lock (gate)
        {
            open = !closed;
        }

        if (open)
        {
            await CloseAsync(0, CancellationToken.None).ConfigureAwait(false);
        }

        state.Dispose();
        stop.Dispose();
        await channel.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Runs <paramref name="attempt" /> under the lock until it returns a value, waiting between tries for the loop to report a change; wakes the loop after each try so what it queued goes out.</summary>
    internal async ValueTask<T> WaitForAsync<T>(Func<T?> attempt, CancellationToken cancellationToken)
        where T : struct
    {
        while (true)
        {
            T? result;
            Task next;
            lock (gate)
            {
                ThrowIfUnusable();
                result = attempt();
                next = changed.Task;
            }

            Wake();
            if (result is { } value)
            {
                return value;
            }

            await next.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads <paramref name="stream" /> through <paramref name="attempt" /> like <see cref="WaitForAsync{T}" />, except that
    /// what the stream received before the connection failed is still delivered, as curl delivers it before it reports the loss;
    /// only a read with nothing left to give fails. When the server's CONNECTION_CLOSE ended the connection after the application
    /// had read from or written to the stream, curl's failure is the ERR_DRAINING of its egress (<see cref="QuicHandshakeFailures.DrainingMessage" />).
    /// </summary>
    internal async ValueTask<T> WaitForReadAsync<T>(QuicStream stream, Func<T?> attempt, CancellationToken cancellationToken)
        where T : struct
    {
        while (true)
        {
            T? result;
            Task next;
            lock (gate)
            {
                (result, next) = AttemptReadLocked(stream, attempt);
            }

            Wake();
            if (result is { } value)
            {
                return value;
            }

            await next.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // One read attempt, called under the lock: its result and the signal to wait on, or the failure when it gave nothing.
    private (T? Result, Task Next) AttemptReadLocked<T>(QuicStream stream, Func<T?> attempt)
        where T : struct
    {
        ObjectDisposedException.ThrowIf(closed, this);
        var result = attempt();
        if (result is null && failure is not null)
        {
            throw ReadFailure(stream, failure);
        }

        return (result, changed.Task);
    }

    // curl's ERR_DRAINING when the server's CONNECTION_CLOSE ended the connection after the stream was read from or written to, else the failure itself.
    private MultiplexedConnectionFailedException ReadFailure(QuicStream stream, MultiplexedConnectionFailedException connectionFailure) =>
        isServerClose && (stream.HasBeenRead || stream.HasBeenWritten)
            ? new MultiplexedConnectionFailedException(connectionFailure.ExitCode, QuicHandshakeFailures.DrainingMessage)
            : connectionFailure;

    /// <summary>Runs <paramref name="change" /> under the lock, then wakes the loop so what it queued goes out.</summary>
    internal void Change(Action change)
    {
        lock (gate)
        {
            ThrowIfUnusable();
            change();
        }

        Wake();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // The sooner of two waits, where Timeout.InfiniteTimeSpan is never.
    private static TimeSpan Earlier(TimeSpan first, TimeSpan second) =>
        second == Timeout.InfiniteTimeSpan || (first != Timeout.InfiniteTimeSpan && first < second) ? first : second;

    private async ValueTask<IMultiplexedStream> WaitForStreamAsync(Func<QuicStreamSet, QuicStream?> take, CancellationToken cancellationToken)
    {
        var stream = await WaitForAsync(() => take(state.Streams) is { } taken ? new StreamHandle(taken) : (StreamHandle?)null, cancellationToken).ConfigureAwait(false);
        return new QuicMultiplexedStream(this, stream.Stream);
    }

    private void ThrowIfUnusable()
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (failure is not null)
        {
            throw failure;
        }
    }

    private void Wake()
    {
        CancellationTokenSource current;
        lock (gate)
        {
            current = wake;
        }

        current.Cancel();
    }

    // Tells every waiter that the streams may have changed.
    private void Signal()
    {
        TaskCompletionSource previous;
        lock (gate)
        {
            previous = changed;
            changed = NewSignal();
        }

        previous.SetResult();
    }

    private async Task RunAsync()
    {
        await Task.Yield();
        var buffer = new byte[ReceiveBufferLength];
        try
        {
            while (!stop.IsCancellationRequested)
            {
                await SendQueuedAsync().ConfigureAwait(false);
                await ReceiveOrTimeOutAsync(buffer).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (stop.IsCancellationRequested && IsAbortedRead(error))
        {
            // CloseAsync stopped the loop.
        }
        catch (Exception error)
        {
            Fail(new MultiplexedConnectionFailedException(CurlExitCode.RecvError, $"QUIC: the datagram channel failed: {error.Message}"));
        }
    }

    private async Task SendQueuedAsync()
    {
        IReadOnlyList<byte[]> datagrams;
        lock (gate)
        {
            wake = new CancellationTokenSource();
            datagrams = state.TakeDatagramsToSend();
        }

        await SendAsync(datagrams).ConfigureAwait(false);
    }

    // How long until the path is due a check: never on a channel that cannot check it.
    private TimeSpan TimeUntilPathCheck => pathChecking is null
        ? Timeout.InfiniteTimeSpan
        : TimeSpan.FromTicks(Math.Max(0, (pathChecking.QuietBeforePathCheck - timeProvider.GetElapsedTime(quietSince)).Ticks));

    // Waits for a datagram until the loss detection, idle or path check timer is due, the pacer lets held data go, or a stream change wakes the loop.
    private async Task ReceiveOrTimeOutAsync(byte[] buffer)
    {
        TimeSpan untilTimeout;
        CancellationToken wakeToken;
        lock (gate)
        {
            untilTimeout = Earlier(Earlier(state.TimeUntilLossDetectionTimeout, state.TimeUntilIdleTimer), state.TimeUntilPacedSend);
            untilTimeout = Earlier(untilTimeout, TimeUntilPathCheck);
            wakeToken = wake.Token;
        }

        using var timer = new CancellationTokenSource(untilTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop.Token, wakeToken, timer.Token);
        try
        {
            var received = await channel.ReceiveAsync(buffer, linked.Token).ConfigureAwait(false);
            if (received.RemoteEndPoint.Equals(channel.ServerEndPoint))
            {
                quietSince = timeProvider.GetTimestamp();
                await ReceiveAsync(buffer.AsMemory(0, received.Length)).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (!stop.IsCancellationRequested && timer.IsCancellationRequested && IsAbortedRead(error))
        {
            await RunDueTimersAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (!stop.IsCancellationRequested && linked.IsCancellationRequested && IsAbortedRead(error))
        {
            // A stream change woke the loop; the next turn sends what it queued.
        }
    }

    // A receive the loop itself cancelled (stop, wake or timer) ends as a cancellation or, on a socket, as an aborted
    // operation (Windows reports SocketError.OperationAborted when the cancel races the read); neither is a channel failure (BL-5565).
    private static bool IsAbortedRead(Exception error) => error is OperationCanceledException or SocketException { SocketErrorCode: SocketError.OperationAborted };

    // Runs the path check, the loss detection timer and the idle timer, whichever is due: probes,
    // keep-alives and the PING that follows a path check go out, and an idle timeout fails the
    // connection. When only the pacer was due, none does anything and the loop's next turn sends
    // what the pacer now lets go.
    private async Task RunDueTimersAsync()
    {
        var checksPath = TimeUntilPathCheck == TimeSpan.Zero;
        if (checksPath)
        {
            await pathChecking!.CheckPathAsync(stop.Token).ConfigureAwait(false);
            quietSince = timeProvider.GetTimestamp();
        }

        await RunStepAsync(() =>
        {
            IReadOnlyList<byte[]> pathPing = checksPath ? state.PingPath() : [];
            IReadOnlyList<byte[]> probes = state.TimeUntilLossDetectionTimeout == TimeSpan.Zero ? state.OnLossDetectionTimeout() : [];
            return [.. pathPing, .. probes, .. state.OnIdleTimer()];
        }).ConfigureAwait(false);
    }

    private Task ReceiveAsync(ReadOnlyMemory<byte> datagram) => RunStepAsync(() => state.Receive(datagram));

    // Runs one step of the connection state under the lock, sends what it returns, then fails the
    // connection when the step failed it or tells the waiters something may have changed.
    private async Task RunStepAsync(Func<IReadOnlyList<byte[]>> step)
    {
        IReadOnlyList<byte[]> datagrams;
        QuicHandshakeFailure? connectionFailure;
        lock (gate)
        {
            datagrams = step();
            connectionFailure = state.Failure;
        }

        await SendAsync(datagrams).ConfigureAwait(false);
        if (connectionFailure is not null)
        {
            Fail(new MultiplexedConnectionFailedException(connectionFailure.ExitCode, connectionFailure.Message), connectionFailure.ServerClose is not null);
            return;
        }

        Signal();
    }

    private void Fail(MultiplexedConnectionFailedException error, bool isServerClose = false)
    {
        lock (gate)
        {
            failure = error;
            this.isServerClose = isServerClose;
        }

        stop.Cancel();
        Signal();
    }

    // Sends at once: the state built only what the pacer lets go now (BL-6536). A datagram leaves
    // the queue once the channel has taken it, so one the stop cancels stays for CloseAsync.
    private async Task SendAsync(IReadOnlyList<byte[]> datagrams)
    {
        foreach (var taken in datagrams)
        {
            unsent.Enqueue(taken);
        }

        while (unsent.TryPeek(out var datagram))
        {
            await channel.SendAsync(datagram, channel.ServerEndPoint, stop.Token).ConfigureAwait(false);
            unsent.Dequeue();
        }
    }

    private readonly record struct StreamHandle(QuicStream Stream);
}

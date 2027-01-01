using System.Collections.Concurrent;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Quic;

/// <summary>
/// A datagram channel wired to a <see cref="QuicTestServer" /> that a connection's loop and a
/// test can use at once: every use of the server is under one lock, and datagrams to receive
/// queue in a <see cref="ConcurrentQueue{T}" /> counted by a <see cref="SemaphoreSlim" />, so a
/// receive the loop cancels never takes a datagram with it. A test can make the server stop
/// answering, send it frames to deliver, queue a datagram from another endpoint, make the next
/// receive fail, or wait, datagram by datagram, until the server has taken what it expects from
/// the client. The channel owns the server and disposes it.
/// </summary>
/// <remarks>
/// Not a <c>System.Threading.Channels</c> channel: on .NET 10.0.12 an unbounded channel loses an
/// item written just after a waiting <c>ReadAsync</c> is cancelled (about 1 in 27,000 such races
/// under load), and the connection's loop cancels its receive on every wake, so a test whose
/// server packet was lost waited forever (BL-1067).
/// </remarks>
internal sealed class QuicTestLiveChannel(QuicTestServer server) : IDatagramChannel
{
    public static readonly EndPoint ClientAddress = new IPEndPoint(IPAddress.Loopback, 50123);

    private readonly ConcurrentQueue<(byte[]? Datagram, EndPoint From, Exception? Error)> inbound = new();

    private readonly SemaphoreSlim inboundCount = new(0);

    /// <summary>How long a test waits for the connection's loop to act before it fails rather than hangs; never how long anything is meant to take.</summary>
    public static readonly TimeSpan HangGuard = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();

    private TaskCompletionSource datagramTaken = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TaskCompletionSource receiveCalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // True while the loop is in a receive it entered with nothing queued.
    private bool receiveWaits;

    private bool silent;

    // What every receive ends with once the receives are broken.
    private Exception? brokenBy;

    /// <summary>When set, a receive its token cancels ends with it, as a receive the cancel aborted (<see cref="AbortedReceive" />) or one that really failed while the cancel raced it does.</summary>
    public Exception? CancelledReceiveFailure { get; set; }

    /// <summary>What a receive ends with on Windows when its cancel meets it as it starts.</summary>
    /// <param name="overStream">Whether the channel is a tunnel over a TCP stream, whose <see cref="IOException" /> wraps the socket's, rather than a UDP socket.</param>
    public static Exception AbortedReceive(bool overStream)
    {
        System.Net.Sockets.SocketException aborted = new((int)System.Net.Sockets.SocketError.OperationAborted);
        return overStream ? new IOException("Unable to read data from the transport connection.", aborted) : aborted;
    }

    /// <summary>When set, a receive its token cancels does not end until this task does, so the loop that was woken or stopped stays where it was.</summary>
    public Task? CancelledReceiveReleased { get; set; }

    /// <summary>When set, every send fails with it, as on a tunnel the proxy has ended.</summary>
    public Exception? SendFailure { get; set; }

    // Completed by the next send, which then ends only when its token cancels it.
    private TaskCompletionSource? nextSendHeld;

    public EndPoint ServerEndPoint => QuicTestChannel.ServerAddress;

    public EndPoint? LocalEndPoint => ClientAddress;

    public bool IsDisposed { get; private set; }

    /// <summary>From now on the server still takes what the client sends but its answers are lost, as on a path that drops everything coming back.</summary>
    public void Silence()
    {
        lock (gate)
        {
            silent = true;
        }
    }

    /// <summary>Has the server send <paramref name="frames" /> in one 1-RTT packet.</summary>
    public void FromServer(params QuicFrame[] frames)
    {
        byte[] datagram;
        lock (gate)
        {
            datagram = server.Protect(QuicPacketType.OneRtt, frames);
        }

        Enqueue((datagram, ServerEndPoint, null));
    }

    /// <summary>Queues a 1-RTT packet the server protected, as if it came from an endpoint other than the server.</summary>
    public void FromElsewhere(params QuicFrame[] frames)
    {
        byte[] datagram;
        lock (gate)
        {
            datagram = server.Protect(QuicPacketType.OneRtt, frames);
        }

        Enqueue((datagram, ClientAddress, null));
    }

    /// <summary>Makes the next receive throw <paramref name="error" />.</summary>
    public void FailNextReceive(Exception error) => Enqueue((null, ServerEndPoint, error));

    /// <summary>
    /// Makes the next receive and every one after it throw <paramref name="error" />, as a broken socket does. The
    /// connection takes an aborted receive for its own when a wake cancels it as it fails, so a test that expects
    /// the failure cannot rest on one receive (BL-7697).
    /// </summary>
    public void BreakReceives(Exception error)
    {
        brokenBy = error;
        FailNextReceive(error);
    }

    /// <summary>Returns the frames of type <typeparamref name="T" /> the server has taken from the client in 1-RTT packets.</summary>
    public List<T> Sent<T>()
        where T : QuicFrame
    {
        lock (gate)
        {
            return QuicStreamTest.Sent<T>(server);
        }
    }

    /// <summary>
    /// Waits until <paramref name="condition" />, a question about what the server has taken from
    /// the client, holds: checks it now and again each time the client sends a datagram, so it never
    /// polls the clock. Fails when the client sends nothing more for <see cref="HangGuard" />.
    /// </summary>
    public async Task WaitUntilSentAsync(Func<bool> condition)
    {
        while (true)
        {
            Task nextDatagram;
            lock (gate)
            {
                nextDatagram = datagramTaken.Task;
            }

            if (condition())
            {
                return;
            }

            await nextDatagram.WaitAsync(HangGuard);
        }
    }

    /// <summary>Makes the next send wait until its token cancels it, without the server taking the datagram.</summary>
    /// <returns>A task that completes once that send is waiting.</returns>
    public Task HoldNextSend()
    {
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        nextSendHeld = held;
        return held.Task;
    }

    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref nextSendHeld, null) is { } held)
        {
            held.SetResult();
            return new ValueTask(Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken));
        }

        if (SendFailure is { } failure)
        {
            return ValueTask.FromException(failure);
        }

        IReadOnlyList<byte[]> answers = [];
        TaskCompletionSource taken;
        lock (gate)
        {
            if (!IsDisposed)
            {
                answers = server.Receive(datagram.ToArray());
            }

            if (silent)
            {
                answers = [];
            }

            taken = datagramTaken;
            datagramTaken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        foreach (byte[] answer in answers)
        {
            Enqueue((answer, ServerEndPoint, null));
        }

        taken.SetResult();
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Waits until the connection's loop is in a <see cref="ReceiveAsync" /> it entered with nothing
    /// queued, so that receive waits on its token: once the server is silenced nothing more is
    /// queued, and only a wake, a timer or a stop ends it. Checks now and again each time the loop
    /// calls a receive, so it never polls the clock. Fails when the loop calls no receive for <see cref="HangGuard" />.
    /// </summary>
    public async Task WaitUntilReceiveWaitsAsync()
    {
        while (true)
        {
            Task nextReceive;
            lock (gate)
            {
                if (receiveWaits)
                {
                    return;
                }

                nextReceive = receiveCalled.Task;
            }

            await nextReceive.WaitAsync(HangGuard);
        }
    }

    public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        TaskCompletionSource called;
        lock (gate)
        {
            receiveWaits = inboundCount.CurrentCount == 0;
            called = receiveCalled;
            receiveCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        called.SetResult();
        try
        {
            await inboundCount.WaitAsync(cancellationToken);

            // The wait ends a cancel asynchronously, so what is queued just after one can still complete it (BL-7692):
            // give the count back, so a cancelled receive takes nothing.
            if (cancellationToken.IsCancellationRequested)
            {
                inboundCount.Release();
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) when (CancelledReceiveReleased is not null)
        {
            await CancelledReceiveReleased;
            throw;
        }
        catch (OperationCanceledException) when (CancelledReceiveFailure is not null)
        {
            throw CancelledReceiveFailure;
        }
        finally
        {
            lock (gate)
            {
                receiveWaits = false;
            }
        }

        inbound.TryDequeue(out (byte[]? Datagram, EndPoint From, Exception? Error) next);
        (byte[]? datagram, EndPoint from, Exception? error) = next;
        if (error is not null)
        {
            if (ReferenceEquals(error, brokenBy))
            {
                FailNextReceive(error);
            }

            throw error;
        }

        datagram!.CopyTo(buffer);
        return new DatagramReceived(datagram!.Length, from);
    }

    // Queues a datagram, or a receive failure, for the client, then counts it.
    private void Enqueue((byte[]? Datagram, EndPoint From, Exception? Error) received)
    {
        inbound.Enqueue(received);
        inboundCount.Release();
    }

    /// <summary>Disposes the server too, which the channel owns; what it took from the client stays readable.</summary>
    public ValueTask DisposeAsync()
    {
        lock (gate)
        {
            IsDisposed = true;
            server.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}

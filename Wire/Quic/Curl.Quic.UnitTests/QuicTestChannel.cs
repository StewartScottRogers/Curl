using System.Diagnostics;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Quic;

/// <summary>
/// A datagram channel wired to a <see cref="QuicTestServer" />: each datagram sent is handed
/// to the server at once and its answers queue up to be received. With no server nothing
/// answers, as a silent UDP peer. A receive with nothing queued waits for cancellation.
/// </summary>
internal sealed class QuicTestChannel(QuicTestServer? server) : IDatagramChannel
{
    public static readonly EndPoint ServerAddress = new IPEndPoint(IPAddress.Loopback, 4433);

    private readonly Queue<(byte[] Datagram, EndPoint From)> inbound = new();

    public EndPoint ServerEndPoint => ServerAddress;

    /// <summary>Gets a semaphore released each time a receive finds nothing queued and starts to wait, so a test moves the clock only once the client is idle.</summary>
    public SemaphoreSlim WaitingToReceive { get; } = new(0);

    /// <summary>Gets every datagram the client sent, in order.</summary>
    public List<byte[]> Sent { get; } = [];

    /// <summary>When set, every send after the first fails with it, as on a tunnel the proxy has ended.</summary>
    public Exception? LaterSendFailure { get; init; }

    /// <summary>When set, a receive its token cancels ends with it, as one the cancel aborted does on Windows.</summary>
    public Exception? CancelledReceiveFailure { get; init; }

    /// <summary>When set, a receive with nothing queued fails with it at once, though nothing cancelled it.</summary>
    public Exception? ReceiveFailure { get; init; }

    /// <summary>Queues a datagram for the client to receive, as if <paramref name="from" /> sent it.</summary>
    public void Enqueue(byte[] datagram, EndPoint from) => inbound.Enqueue((datagram, from));

    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
    {
        Assert.AreEqual(ServerAddress, destination);
        if (Sent.Count > 0 && LaterSendFailure is { } failure)
        {
            return ValueTask.FromException(failure);
        }

        Sent.Add(datagram.ToArray());
        foreach (byte[] answer in server?.Receive(datagram.ToArray()) ?? [])
        {
            inbound.Enqueue((answer, ServerAddress));
        }

        return ValueTask.CompletedTask;
    }

    public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (inbound.TryDequeue(out (byte[] Datagram, EndPoint From) next))
        {
            next.Datagram.CopyTo(buffer);
            return new DatagramReceived(next.Datagram.Length, next.From);
        }

        if (ReceiveFailure is not null)
        {
            throw ReceiveFailure;
        }

        WaitingToReceive.Release();
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException) when (CancelledReceiveFailure is not null)
        {
            throw CancelledReceiveFailure;
        }

        throw new UnreachableException();
    }

    public ValueTask DisposeAsync()
    {
        WaitingToReceive.Dispose();
        return ValueTask.CompletedTask;
    }
}

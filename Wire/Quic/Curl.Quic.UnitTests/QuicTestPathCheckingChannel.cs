using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Quic;

/// <summary>A <see cref="QuicTestLiveChannel" /> that counts how often its path is checked.</summary>
internal sealed class QuicTestPathCheckingChannel(QuicTestLiveChannel inner) : IPathCheckingDatagramChannel
{
    private int checks;

    public int Checks => Volatile.Read(ref checks);

    public TimeSpan QuietBeforePathCheck => TimeSpan.FromSeconds(1);

    public EndPoint ServerEndPoint => inner.ServerEndPoint;

    public EndPoint? LocalEndPoint => inner.LocalEndPoint;

    public ValueTask CheckPathAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref checks);
        return ValueTask.CompletedTask;
    }

    public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) =>
        inner.SendAsync(datagram, destination, cancellationToken);

    public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        inner.ReceiveAsync(buffer, cancellationToken);

    public ValueTask DisposeAsync() => inner.DisposeAsync();
}

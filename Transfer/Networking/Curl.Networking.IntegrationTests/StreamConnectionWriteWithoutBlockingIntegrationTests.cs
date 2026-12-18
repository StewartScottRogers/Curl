using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Pins BL-6872 (ADR-1656) over a real loopback socket pair whose peer does not read: a write that does not wait takes
/// bytes (part of a large buffer on Linux and macOS; Windows may take it whole, buffering past the send buffer size),
/// then none at once, and takes bytes again once the peer reads, all with a read pending.
/// </summary>
[TestClass]
public sealed class StreamConnectionWriteWithoutBlockingIntegrationTests
{
    [TestMethod]
    [TestCategory("Integration")]
    public async Task WriteWithoutBlockingAsync_WhilePeerDoesNotRead_TakesPartThenNothingAtOnceThenMoreAfterThePeerReads()
    {
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(60));
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        using Socket client = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { SendBufferSize = 4096 };
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, cancellation.Token);
        using Socket server = await listener.AcceptSocketAsync(cancellation.Token);
        server.ReceiveBufferSize = 4096;
        await using StreamConnection connection = new(new NetworkStream(client), client.RemoteEndPoint);
        Task<int> pendingRead = connection.ReadAsync(new byte[16], cancellation.Token).AsTask();
        byte[] big = new byte[64 * 1024 * 1024];

        int first = await connection.WriteWithoutBlockingAsync(big, cancellation.Token);
        long total = first;
        int taken;
        do
        {
            taken = await connection.WriteWithoutBlockingAsync(big, cancellation.Token);
            total += taken;
        }
        while (taken > 0);
        int whileFull = await connection.WriteWithoutBlockingAsync(new byte[] { 1 }, cancellation.Token);

        Assert.IsGreaterThan(0, first, "part of the buffer fits an empty socket");
        Assert.IsLessThanOrEqualTo(big.Length, first, "never more than was offered");
        Assert.AreEqual(0, whileFull, "a full socket takes none");
        Assert.IsFalse(pendingRead.IsCompleted, "the pending read is undisturbed");

        byte[] drain = new byte[65536];
        long drained = 0;
        while (drained < total)
        {
            drained += await server.ReceiveAsync(drain, cancellation.Token);
        }

        int afterDrain = await connection.WriteWithoutBlockingAsync(new byte[] { 1 }, cancellation.Token);

        Assert.AreEqual(1, afterDrain, "once the peer has read, the socket takes bytes again");
        Assert.IsFalse(pendingRead.IsCompleted, "the pending read is still undisturbed");
        await server.SendAsync(new byte[] { 9 }, cancellation.Token);
        Assert.AreEqual(1, await pendingRead, "the pending read still gets what the peer sends");
    }
}

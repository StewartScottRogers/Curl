using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Over a loopback socket: what the peer had sent before the send side was shut down is still read, as a TLS connection
/// waiting for its peer's answer needs (ADR-2006).
/// </summary>
[TestClass]
[TestCategory("Integration")]
public sealed class StreamConnectionReadAfterShutDownIntegrationTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ShutDownSendingAsync_WithBytesAlreadyReceived_StillReadsThem()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, TestContext.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.CancellationToken);
        await using var connection = new StreamConnection(client.GetStream(), remoteEndPoint: null);
        await peer.GetStream().WriteAsync("answer"u8.ToArray(), TestContext.CancellationToken);
        while (client.Available < 6)
        {
            await Task.Delay(10, TestContext.CancellationToken);
        }

        await connection.ShutDownSendingAsync(TestContext.CancellationToken);
        byte[] read = new byte[6];
        int count = await connection.ReadAsync(read, TestContext.CancellationToken);

        Assert.AreEqual("answer"u8.Length, count);
        CollectionAssert.AreEqual("answer"u8.ToArray(), read);
    }
}

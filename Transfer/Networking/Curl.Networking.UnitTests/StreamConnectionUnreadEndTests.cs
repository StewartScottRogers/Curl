using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Pins the check <see cref="StreamConnection" /> runs before each write over a real loopback
/// socket: a peer's FIN the stream has not read yet is reported, and a socket with nothing
/// waiting is not (AF-0457, BL-4180). The peer sends no byte, only its FIN.
/// </summary>
[TestClass]
public sealed class StreamConnectionUnreadEndTests
{
    [TestMethod]
    public async Task HasUnreadBytesOrEndBeforeWrite_OverASocketWhosePeerSentItsFin_IsTrue()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        await using var connection = new StreamConnection(client.GetStream(), remoteEndPoint: null);

        peer.Client.Shutdown(SocketShutdown.Send);
        bool finArrived = client.Client.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead);

        Assert.IsTrue(finArrived, "The peer's FIN did not arrive.");
        Assert.AreEqual(0, client.Client.Available);
        Assert.IsTrue(connection.HasUnreadBytesOrEndBeforeWrite(client.GetStream()));
    }

    [TestMethod]
    public async Task HasUnreadBytesOrEndBeforeWrite_OverASocketWithNothingWaiting_IsFalse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        await using var connection = new StreamConnection(client.GetStream(), remoteEndPoint: null);

        Assert.IsFalse(connection.HasUnreadBytesOrEndBeforeWrite(client.GetStream()));
    }

    // The socket looked readable, but the read the connection keeps pending took the bytes before the peek: the peek
    // finds an empty socket. A peek that waited there hung HTTP/2 uploads for good (BL-7156).
    [TestMethod]
    public async Task PeeksEnd_OverASocketWhoseBytesAnotherReadTook_IsFalseWithoutWaiting()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        using TcpClient peer = await listener.AcceptTcpClientAsync();

        bool endSeen = await Task.Run(() => StreamConnection.PeeksEnd(client.Client)).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.IsFalse(endSeen);
        Assert.IsTrue(client.Client.Blocking, "The socket was left in non-blocking mode.");
    }

    [TestMethod]
    public async Task HasUnreadBytesOrEndBeforeWrite_OverASocketWhosePeerReset_IsFalse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        await using var connection = new StreamConnection(client.GetStream(), remoteEndPoint: null);

        peer.Client.LingerState = new LingerOption(true, 0);
        peer.Client.Close();
        bool resetArrived = client.Client.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead);

        Assert.IsTrue(resetArrived, "The peer's reset did not arrive.");
        Assert.IsFalse(connection.HasUnreadBytesOrEndBeforeWrite(client.GetStream()), "A reset is not the peer's FIN.");
    }
}

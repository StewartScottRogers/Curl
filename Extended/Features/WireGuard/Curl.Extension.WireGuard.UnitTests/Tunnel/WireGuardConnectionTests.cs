using System.Net;
using Curl.Extension.WireGuard.IpStack;
using Curl.Extension.WireGuard.Tunnel;

namespace Curl.Extension.WireGuard.UnitTests.Tunnel;

/// <summary>Checks the connection that owns a TCP stream inside a tunnel and its port there.</summary>
[TestClass]
public sealed class WireGuardConnectionTests
{
    [TestMethod]
    public async Task ReadWriteFlushAndDispose_OverTheStream_PassThroughAndGiveThePortBack()
    {
        var (_, tunnel, _) = await WireGuardPacketTunnelTests.OpenTunnelAsync();
        int released = 0;
        WireGuardTunnelPort port = new(tunnel, IpPacketCodec.TcpProtocol, 50000, _ =>
        {
            released++;
            return ValueTask.CompletedTask;
        });
        MemoryStream stream = new();
        IPEndPoint remote = new(IPAddress.Parse("10.0.0.1"), 80);
        WireGuardConnection connection = new(stream, port, remote);

        await connection.WriteAsync(new byte[] { 1, 2 }, CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        stream.Position = 0;
        byte[] buffer = new byte[2];
        int read = await connection.ReadAsync(buffer, CancellationToken.None);
        await connection.DisposeAsync();
        tunnel.Dispose();

        Assert.IsFalse(connection.IsSecure);
        Assert.AreEqual(remote, connection.RemoteEndPoint);
        Assert.AreEqual(2, read);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, buffer);
        Assert.IsFalse(stream.CanRead);
        Assert.AreEqual(1, released);
    }
}

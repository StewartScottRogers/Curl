using Curl.Extension.WireGuard.IpStack;
using Curl.Extension.WireGuard.Tunnel;

namespace Curl.Extension.WireGuard.UnitTests.Tunnel;

/// <summary>Checks one connection's port in a shared tunnel.</summary>
[TestClass]
public sealed class WireGuardTunnelPortTests
{
    [TestMethod]
    public async Task DisposeAsync_Twice_GivesTheHoldBackOnce()
    {
        int released = 0;
        WireGuardTunnelPort port = Port(() => released++);

        await port.DisposeAsync();
        await port.DisposeAsync();

        Assert.AreEqual(1, released);
    }

    [TestMethod]
    public async Task SendAsyncAndReceiveAsync_AfterDispose_Throw()
    {
        WireGuardTunnelPort port = Port(() => { });

        await port.DisposeAsync();

        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await port.SendAsync(new byte[] { 0x45 }, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await port.ReceiveAsync(CancellationToken.None));
    }

    [TestMethod]
    public async Task ReceiveAsync_AfterTheTunnelFails_GivesThePacketsAlreadyHereThenTheFailure()
    {
        WireGuardTunnelPort port = Port(() => { });
        TimeoutException failure = new("no response");

        port.Deliver(new byte[] { 1 });
        port.Fail(failure);
        port.Fail(new IOException("a later one"));

        Assert.AreEqual(1, (await port.ReceiveAsync(CancellationToken.None)).Span[0]);
        Assert.AreSame(failure, await Assert.ThrowsExactlyAsync<TimeoutException>(async () => await port.ReceiveAsync(CancellationToken.None)));
    }

    [TestMethod]
    public async Task Deliver_MoreThanTheBacklog_DropsTheNewest()
    {
        WireGuardTunnelPort port = Port(() => { });
        for (int packet = 0; packet <= WireGuardTunnelPort.ReceiveBacklog; packet++)
        {
            port.Deliver(BitConverter.GetBytes(packet));
        }

        port.Fail(new IOException("end"));

        for (int packet = 0; packet < WireGuardTunnelPort.ReceiveBacklog; packet++)
        {
            Assert.AreEqual(packet, BitConverter.ToInt32((await port.ReceiveAsync(CancellationToken.None)).Span));
        }

        await Assert.ThrowsExactlyAsync<IOException>(async () => await port.ReceiveAsync(CancellationToken.None));
    }

    private static WireGuardTunnelPort Port(Action released) =>
        new(new UnusedPacketChannel(), IpPacketCodec.TcpProtocol, 50000, _ =>
        {
            released();
            return ValueTask.CompletedTask;
        });

    private sealed class UnusedPacketChannel : IIpPacketChannel
    {
        public ValueTask SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken) => throw new AssertFailedException("nothing is sent");

        public ValueTask<ReadOnlyMemory<byte>> ReceiveAsync(CancellationToken cancellationToken) => throw new AssertFailedException("the port reads no socket");
    }
}

using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.QuicMigration;

/// <summary>
/// Checks that a <see cref="MigratingDatagramChannel" /> leaves a path that stopped delivering with no socket error,
/// as a download's does (RFC 9000 section 9.2, ADR-1886), over fake channels with no network.
/// </summary>
[TestClass]
public sealed class MigratingDatagramChannelPathCheckTests
{
    private static readonly byte[] OneRtt = [0x41, 0x0A, 0x0B];
    private static readonly IPAddress NewAddress = IPAddress.Parse("10.2.0.2");

    [TestMethod]
    public async Task CheckPath_ServerNowReachedFromAnotherAddress_MovesThere()
    {
        FakeDatagramConnector connector = new();
        FakeDatagramChannel first = new(5000);
        FakeDatagramChannel second = connector.Add(5001);
        second.LocalEndPoint = new IPEndPoint(NewAddress, 5001);
        await using MigratingDatagramChannel channel = await HandshakenAsync(first, connector);

        await channel.CheckPathAsync(CancellationToken.None);
        await channel.SendAsync(OneRtt, FakeDatagramChannel.Server, CancellationToken.None);

        Assert.IsTrue(first.IsDisposed);
        Assert.AreEqual(1, channel.Migrations);
        Assert.HasCount(1, second.Sent);
        Assert.AreSame(second.LocalEndPoint, channel.LocalEndPoint);
        Assert.AreEqual(TimeSpan.FromSeconds(1), channel.QuietBeforePathCheck);
    }

    [TestMethod]
    [DataRow("127.0.0.1")]
    [DataRow("0.0.0.0")]
    [DataRow("::")]
    public async Task CheckPath_SameAddressOrNoRoute_KeepsTheChannelAndDisposesTheProbe(string probeAddress)
    {
        FakeDatagramConnector connector = new();
        FakeDatagramChannel first = new(5000);
        FakeDatagramChannel probe = connector.Add(5001);
        probe.LocalEndPoint = new IPEndPoint(IPAddress.Parse(probeAddress), 5001);
        await using MigratingDatagramChannel channel = await HandshakenAsync(first, connector);

        await channel.CheckPathAsync(CancellationToken.None);

        Assert.IsTrue(probe.IsDisposed);
        Assert.IsFalse(first.IsDisposed);
        Assert.AreEqual(0, channel.Migrations);
    }

    [TestMethod]
    public async Task CheckPath_ProbeWithNoLocalAddress_KeepsTheChannel()
    {
        FakeDatagramConnector connector = new();
        FakeDatagramChannel first = new(5000);
        FakeDatagramChannel probe = connector.Add(5001);
        probe.LocalEndPoint = null;
        await using MigratingDatagramChannel channel = await HandshakenAsync(first, connector);

        await channel.CheckPathAsync(CancellationToken.None);

        Assert.IsTrue(probe.IsDisposed);
        Assert.AreEqual(0, channel.Migrations);
    }

    [TestMethod]
    public async Task CheckPath_NoChannelOpens_KeepsTheChannel()
    {
        FakeDatagramChannel first = new(5000);
        FakeDatagramConnector connector = new();
        await using MigratingDatagramChannel channel = await HandshakenAsync(first, connector);

        await channel.CheckPathAsync(CancellationToken.None);

        Assert.IsFalse(first.IsDisposed);
        Assert.HasCount(1, connector.Opens);
        Assert.AreEqual(0, channel.Migrations);
    }

    [TestMethod]
    public async Task CheckPath_BeforeTheHandshakeIsConfirmed_OpensNothing()
    {
        FakeDatagramConnector connector = new();
        await using MigratingDatagramChannel channel = new(new FakeDatagramChannel(5000), connector, "example.com", 443);

        await channel.CheckPathAsync(CancellationToken.None);

        Assert.IsEmpty(connector.Opens);
    }

    private static async Task<MigratingDatagramChannel> HandshakenAsync(FakeDatagramChannel first, FakeDatagramConnector connector)
    {
        MigratingDatagramChannel channel = new(first, connector, "example.com", 443);
        first.Enqueue(OneRtt);
        await channel.SendAsync(OneRtt, FakeDatagramChannel.Server, CancellationToken.None);
        await channel.ReceiveAsync(new byte[16], CancellationToken.None);
        first.Sent.Clear();
        return channel;
    }
}

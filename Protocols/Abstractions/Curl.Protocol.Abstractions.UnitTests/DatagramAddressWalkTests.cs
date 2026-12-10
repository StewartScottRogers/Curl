using System.Net;
using System.Net.Sockets;

namespace Curl.Protocol.Abstractions;

/// <summary>Checks the walk over the addresses a datagram server's host name resolved to (EXT-197).</summary>
[TestClass]
public sealed class DatagramAddressWalkTests
{
    private static readonly IPAddress[] Localhost = [IPAddress.IPv6Loopback, IPAddress.Loopback];

    [TestMethod]
    public void Next_AfterTheFirstIsRefused_GivesTheSecondThenNull()
    {
        var walk = new DatagramAddressWalk(new DatagramResolution("localhost", 53, Localhost, false));

        walk.Refused(new IPEndPoint(IPAddress.IPv6Loopback, 53));

        Assert.AreEqual(IPAddress.Loopback, walk.Next());
        Assert.IsNull(walk.Next());
    }

    [TestMethod]
    public void Next_NothingRefused_GivesEveryAddressInOrder()
    {
        var walk = new DatagramAddressWalk(new DatagramResolution("localhost", 53, Localhost, false));

        Assert.AreEqual(IPAddress.IPv6Loopback, walk.Next());
        Assert.AreEqual(IPAddress.Loopback, walk.Next());
        Assert.IsNull(walk.Next());
    }

    [TestMethod]
    public void Next_TheResolutionIsUnknown_GivesNull()
    {
        Assert.IsNull(new DatagramAddressWalk(null).Next());
    }

    [TestMethod]
    public void Refused_AnEndPointThatIsNotAnIpEndPoint_ForgetsNothing()
    {
        var walk = new DatagramAddressWalk(new DatagramResolution("localhost", 53, Localhost, false));

        walk.Refused(new DnsEndPoint("localhost", 53));

        Assert.AreEqual(IPAddress.IPv6Loopback, walk.Next());
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionReset, true)]
    [DataRow(SocketError.ConnectionRefused, true)]
    [DataRow(SocketError.TimedOut, false)]
    public void IsPortUnreachable_ASubclassedSocketException_IsOnlyTrueForARefusal(SocketError error, bool expected)
    {
        Assert.AreEqual(expected, DatagramAddressWalk.IsPortUnreachable(new SubclassedSocketException(error)));
    }

    [TestMethod]
    public void IsPortUnreachable_APlainSocketException_IsFalse()
    {
        Assert.IsFalse(DatagramAddressWalk.IsPortUnreachable(new SocketException((int)SocketError.ConnectionReset)));
    }

    private sealed class SubclassedSocketException(SocketError error) : SocketException((int)error);
}

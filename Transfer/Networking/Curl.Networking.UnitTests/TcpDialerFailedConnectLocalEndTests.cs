using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Pins that a refused connect names its local end, as curl's <c>-v</c> line does (BL-7355): curl 8.24.0 writes
/// <c>from 0.0.0.0 port N</c> on Windows and <c>from 127.0.0.1 port N</c> on Linux for a loopback address.
/// </summary>
[TestClass]
public sealed class TcpDialerFailedConnectLocalEndTests
{
    [TestMethod]
    [OSCondition(OperatingSystems.Windows | OperatingSystems.Linux)]
    public async Task DialAsync_ARefusedLoopbackConnect_NamesTheLocalAddressAndPort()
    {
        var closed = new TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        var endPoint = (IPEndPoint)closed.LocalEndpoint;
        closed.Stop();

        var failure = await Assert.ThrowsExactlyAsync<BoundConnectFailedException>(
            async () => await new TcpDialer().DialAsync(endPoint, CancellationToken.None));

        Assert.AreEqual(SocketError.ConnectionRefused, failure.SocketErrorCode);
        Assert.AreEqual(OperatingSystem.IsWindows() ? IPAddress.Any : IPAddress.Loopback, failure.LocalEndPoint.Address);
        Assert.AreNotEqual(0, failure.LocalEndPoint.Port);
    }

    [TestMethod]
    [DataRow(AddressFamily.InterNetwork, "0.0.0.0")]
    [DataRow(AddressFamily.InterNetworkV6, "::")]
    public void BindToAnyPortOffWindows_OffWindows_BindsAnyAddressOfTheFamily(AddressFamily family, string anyAddress)
    {
        using var socket = new Socket(family, SocketType.Stream, ProtocolType.Tcp);

        TcpDialer.BindToAnyPortOffWindows(socket, isWindows: false);

        var bound = (IPEndPoint)socket.LocalEndPoint!;
        Assert.AreEqual(IPAddress.Parse(anyAddress), bound.Address);
        Assert.AreNotEqual(0, bound.Port);
    }

    [TestMethod]
    public void BindToAnyPortOffWindows_OnWindows_LeavesTheSocketUnbound()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        TcpDialer.BindToAnyPortOffWindows(socket, isWindows: true);

        Assert.IsFalse(socket.IsBound);
    }

    [TestMethod]
    public void BindToAnyPortOffWindows_ASocketAlreadyBound_KeepsItsLocalEnd()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var bound = socket.LocalEndPoint;

        TcpDialer.BindToAnyPortOffWindows(socket, isWindows: false);

        Assert.AreEqual(bound, socket.LocalEndPoint);
    }
}

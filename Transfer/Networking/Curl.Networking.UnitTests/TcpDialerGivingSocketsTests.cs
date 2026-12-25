using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="ITcpDialer.GivingSocketsTo" />: a socket given away is only ever closed by its taker, as libcurl leaves
/// closing to <c>CURLOPT_CLOSESOCKETFUNCTION</c> (BL-7243, ADR-1836). The loopback sockets are connected without a byte
/// sent, so these are unit tests (ADR-0421).
/// </summary>
[TestClass]
public sealed class TcpDialerGivingSocketsTests
{
    [TestMethod]
    public void OpenSocket_NoTaker_GivesASocketItsCallerCloses()
    {
        var socket = new TcpDialer().OpenSocket(new IPEndPoint(IPAddress.Loopback, 1), ProtocolType.Tcp);
        var handle = socket.Handle;

        Assert.AreEqual(SocketType.Stream, SocketTypeOf(handle));
        socket.Dispose();

        Assert.IsTrue(socket.SafeHandle.IsClosed);
    }

    [TestMethod]
    public void OpenSocket_WithATaker_GivesItTheEndPointAndASocketThatStaysOpenWhenTheDialerIsDoneWithIt()
    {
        List<(EndPoint EndPoint, nint Handle)> taken = [];
        var endPoint = new IPEndPoint(IPAddress.Loopback, 1);
        var dialer = (TcpDialer)new TcpDialer().GivingSocketsTo((remote, handle) => taken.Add((remote, handle)));

        var socket = dialer.OpenSocket(endPoint, ProtocolType.Tcp);
        var used = socket.Handle;
        socket.Dispose();

        CollectionAssert.AreEqual(new[] { ((EndPoint)endPoint, used) }, taken);
        Assert.AreEqual(SocketType.Stream, SocketTypeOf(used));
        CloseSocket(used);
    }

    [TestMethod]
    public async Task DialAsync_WithATaker_EndsTheConnectionWithoutEndingTheSocket()
    {
        nint taken = 0;
        using var listener = Listen();
        var dialer = new TcpDialer().GivingSocketsTo((_, handle) => taken = handle);
        var dialed = await dialer.DialAsync((IPEndPoint)listener.LocalEndPoint!, CancellationToken.None);
        using var accepted = await listener.AcceptAsync();
        Assert.AreEqual(taken, dialed.Connection.SocketHandle);
        var reading = dialed.Connection.ReadAsync(new byte[1], CancellationToken.None).AsTask();

        await dialed.Connection.DisposeAsync();

        await Assert.ThrowsAsync<IOException>(() => reading);
        Assert.IsFalse(accepted.Poll(100_000, SelectMode.SelectRead), "the peer was told the connection ended before the taker closed the socket");
        CloseSocket(taken);
        Assert.IsTrue(accepted.Poll(5_000_000, SelectMode.SelectRead), "the taker's close did not reach the peer");
        Assert.AreEqual(0, accepted.Receive(new byte[1]));
    }

    [TestMethod]
    public async Task DialAsync_WithATakerAndARefusedConnect_LeavesTheSocketOpen()
    {
        nint taken = 0;
        using var refused = await RefusedLoopbackPort.OpenAsync();
        var dialer = new TcpDialer().GivingSocketsTo((_, handle) => taken = handle);

        await Assert.ThrowsAsync<SocketException>(async () => await dialer.DialAsync(refused.EndPoint, CancellationToken.None));

        Assert.AreEqual(SocketType.Stream, SocketTypeOf(taken));
        CloseSocket(taken);
    }

    [TestMethod]
    public async Task DialUnixSocketAsync_WithATaker_LeavesTheSocketOpen()
    {
        nint taken = 0;
        var directory = Directory.CreateTempSubdirectory("cu");
        try
        {
            var path = Path.Combine(directory.FullName, "s");
            using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(path));
            listener.Listen();
            var dialer = new TcpDialer().GivingSocketsTo((_, handle) => taken = handle);
            var connection = await dialer.DialUnixSocketAsync(new UnixSocketAddress(path, IsAbstract: false), CancellationToken.None);
            using var accepted = await listener.AcceptAsync();

            await connection.DisposeAsync();

            Assert.IsFalse(accepted.Poll(100_000, SelectMode.SelectRead), "the peer was told the connection ended before the taker closed the socket");
            CloseSocket(taken);
            Assert.IsTrue(accepted.Poll(5_000_000, SelectMode.SelectRead), "the taker's close did not reach the peer");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public async Task DialSuppliedSocketAsync_OpenerClosesTheSocketOrNot_TellsThePeerOnlyWhenItDoesNot(bool openerClosesSocket, bool peerSeesTheEnd)
    {
        using var listener = Listen();
        using var supplied = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        var dialed = await TcpDialer.DialSuppliedSocketAsync(supplied.Handle, alreadyConnected: false, openerClosesSocket, (IPEndPoint)listener.LocalEndPoint!, CancellationToken.None);
        using var accepted = await listener.AcceptAsync();

        await dialed.Connection.DisposeAsync();

        Assert.AreEqual(peerSeesTheEnd, accepted.Poll(200_000, SelectMode.SelectRead));
    }

    [TestMethod]
    public void OtherHooks_SetBeforeOrAfter_KeepTheTaker()
    {
        List<nint> published = [];
        List<nint> taken = [];
        ITcpDialer first = new TcpDialer().GivingSocketsTo((_, handle) => taken.Add(handle));
        ITcpDialer last = new TcpDialer().PublishingSocketsTo(published.Add).GivingSocketsTo((_, handle) => taken.Add(handle));

        ((TcpDialer)first.PublishingSocketsTo(published.Add)).OpenSocket(new IPEndPoint(IPAddress.Loopback, 1), ProtocolType.Tcp).Dispose();
        ((TcpDialer)first.HoldingFailedSocketsUntil(_ => ValueTask.CompletedTask)).OpenSocket(new IPEndPoint(IPAddress.Loopback, 1), ProtocolType.Tcp).Dispose();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        ((TcpDialer)last).PublishCreated(socket);

        Assert.HasCount(2, taken);
        taken.ForEach(CloseSocket);
        CollectionAssert.AreEqual(new[] { socket.Handle }, published);
    }

    [TestMethod]
    public void GivingSocketsTo_NullTaker_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new TcpDialer().GivingSocketsTo(null!));

    [TestMethod]
    public void GivingSocketsTo_DialerCreatingNoSocket_GivesItselfByDefault()
    {
        ITcpDialer dialer = new FakeTcpDialer();

        Assert.AreSame(dialer, dialer.GivingSocketsTo((_, _) => { }));
    }

    [TestMethod]
    public void LetGo_NullOwner_Throws() => Assert.ThrowsExactly<ArgumentNullException>(() => SocketOwnership.LetGo(null!));

    private static Socket Listen()
    {
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        return listener;
    }

    // Asks the operating system about the number; one that is no open socket throws.
    private static SocketType SocketTypeOf(nint handle)
    {
        using var view = SocketOwnership.ViewOf(handle);
        return view.SocketType;
    }

    // As a program's own close does: disposing the bare handle instead resets the connection, which the peer reads as an error.
    private static void CloseSocket(nint handle) => new Socket(new SafeSocketHandle(handle, ownsHandle: true)).Dispose();
}

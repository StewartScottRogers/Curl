using System.Net;
using System.Net.Sockets;
using Curl.Api.Callbacks;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// BL-7243, ADR-1836: with a <c>CURLOPT_CLOSESOCKETFUNCTION</c> set, that callback alone closes the socket, as libcurl
/// calls it in place of <c>close()</c>. The engine does nothing to the socket's number afterwards, so another socket that
/// was given the number is left alone. The loopback listeners are connected without a byte sent.
/// </summary>
[TestClass]
public sealed class CloseSocketCallbackOwnershipTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DisposeAsync_CallbackLeavesTheSocketOpen_TheEngineNeitherShutsItDownNorClosesIt(bool withSocketOption)
    {
        using Socket listener = Listen();
        nint seen = 0;
        SocketCallbackConnector connector = CreateReal(CallbacksOf(withSocketOption, handle => seen = handle));

        ConnectResult result = await connector.ConnectAsync(TargetOf(listener), CancellationToken.None);
        using Socket accepted = await listener.AcceptAsync();
        nint? used = result.Connection!.SocketHandle;
        await result.Connection.DisposeAsync();

        Assert.AreEqual(used, seen);
        Assert.IsFalse(accepted.Poll(100_000, SelectMode.SelectRead), "the peer sees the connection ended, though nobody closed the socket");
        using (Socket view = SocketOwnership.ViewOf(seen))
        {
            Assert.AreEqual(SocketType.Stream, view.SocketType);
        }

        CloseSocket(seen);
    }

    // Linux gives the lowest free number, so the listener opened in the callback gets the number just closed; Windows often does.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DisposeAsync_CallbackClosesTheSocketAndItsNumberIsGivenAway_TheNewSocketStillWorks(bool withSocketOption)
    {
        using Socket listener = Listen();
        List<Socket> opened = [];
        SocketCallbackConnector connector = CreateReal(CallbacksOf(withSocketOption, handle =>
        {
            CloseSocket(handle);
            opened.Add(Listen());
        }));

        ConnectResult result = await connector.ConnectAsync(TargetOf(listener), CancellationToken.None);
        await result.Connection!.DisposeAsync();
        await result.Connection.DisposeAsync();

        Assert.HasCount(1, opened);
        using Socket later = opened[0];
        using Socket client = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await client.ConnectAsync(later.LocalEndPoint!);
        using Socket accepted = await later.AcceptAsync();
        Assert.IsTrue(accepted.Connected);
    }

    [TestMethod]
    public async Task ConnectAsync_RefusedConnect_GivesTheCallbackTheOpenSocketOnce()
    {
        int port;
        using (Socket closedAtOnce = Listen())
        {
            port = ((IPEndPoint)closedAtOnce.LocalEndPoint!).Port;
        }

        List<SocketType> closed = [];
        SocketCallbackConnector connector = CreateReal(CallbacksOf(withSocketOption: false, handle =>
        {
            using (Socket view = SocketOwnership.ViewOf(handle))
            {
                closed.Add(view.SocketType);
            }

            CloseSocket(handle);
        }));

        ConnectResult result = await connector.ConnectAsync(new("127.0.0.1", port, UseTls: false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { SocketType.Stream }, closed);
    }

    [TestMethod]
    public async Task ConnectAsync_ThrowsAfterTheDialerGaveASocket_StillCallsTheCallback()
    {
        List<nint> closed = [];
        SocketCallbackConnector connector = Create(new OpenerUsingConnector(opener => opener.CreatedSocketTaker!(EndPoint, 5150), () => throw new OperationCanceledException()), closed.Add);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await connector.ConnectAsync(new("h", 1, UseTls: false), CancellationToken.None));

        CollectionAssert.AreEqual(new nint[] { 5150 }, closed);
    }

    [TestMethod]
    public async Task ConnectAsync_ThrowsBeforeAnySocketOpened_CallsNothing()
    {
        List<nint> closed = [];
        SocketCallbackConnector connector = Create(new OpenerUsingConnector(_ => { }, () => throw new OperationCanceledException()), closed.Add);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await connector.ConnectAsync(new("h", 1, UseTls: false), CancellationToken.None));

        Assert.IsEmpty(closed);
    }

    [TestMethod]
    public async Task ConnectAsync_UnixSocketGivenButTheConnectFails_CallsTheCallbackAndReturnsTheFailure()
    {
        List<nint> closed = [];
        ConnectResult failure = ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS");
        SocketCallbackConnector connector = Create(new OpenerUsingConnector(opener => opener.CreatedSocketTaker!(EndPoint, 5150), () => failure), closed.Add);

        ConnectResult result = await connector.ConnectAsync(new("h", 1, UseTls: false), CancellationToken.None);

        Assert.AreSame(failure, result);
        CollectionAssert.AreEqual(new nint[] { 5150 }, closed);
    }

    [TestMethod]
    public void CreatedSocketTaker_OnlyWithACloseSocketCallbackAndNoOpenSocketCallback()
    {
        Assert.IsNotNull(OpenerOf(new EasyCallbackOptions { CloseSocket = _ => 0 }).CreatedSocketTaker);
        Assert.IsNull(OpenerOf(new EasyCallbackOptions { SocketOption = (_, _) => SocketOptionResult.Ok }).CreatedSocketTaker);
        Assert.IsNull(OpenerOf(new EasyCallbackOptions { OpenSocket = (_, _) => new CurlSocket(9), CloseSocket = _ => 0 }).CreatedSocketTaker);
    }

    [TestMethod]
    public void CreatedSocketTaker_TwoAttemptsToTheSameAddress_KeepsBothSockets()
    {
        List<nint> closed = [];
        SocketCallbackConnector.AttemptSocketOpener opener = OpenerOf(new EasyCallbackOptions { CloseSocket = socket => { closed.Add(socket.Handle); return 0; } });

        opener.Open(EndPoint);
        opener.CreatedSocketTaker!(EndPoint, 51);
        opener.Open(EndPoint);
        opener.CreatedSocketTaker!(EndPoint, 52);
        opener.TakeOpened()!.Close();

        CollectionAssert.AreEqual(new nint[] { 51, 52 }, closed);
    }

    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(false, true, true)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void Open_SuppliedSocket_SaysWhetherTheOpenerClosesIt(bool openSocket, bool closeSocket, bool expected)
    {
        SocketCallbackConnector.AttemptSocketOpener opener = OpenerOf(new EasyCallbackOptions
        {
            OpenSocket = openSocket ? (_, _) => new CurlSocket(4711) : null,
            SocketOption = (_, _) => SocketOptionResult.Ok,
            CloseSocket = closeSocket ? CloseReal : null,
        });

        TcpSocketOpenDecision decision = opener.Open(EndPoint);
        opener.TakeOpened()!.Close();

        Assert.IsNotNull(decision.SuppliedHandle);
        Assert.AreEqual(expected, decision.OpenerClosesSocket);

        int CloseReal(CurlSocket socket)
        {
            if (!openSocket)
            {
                CloseSocket(socket.Handle);
            }

            return 0;
        }
    }

    private static IPEndPoint EndPoint { get; } = new(IPAddress.Loopback, 1);

    private static SocketCallbackConnector.AttemptSocketOpener OpenerOf(EasyCallbackOptions callbacks) => new(callbacks, new CurlSocketHandles(), suppliesSockets: true);

    private static EasyCallbackOptions CallbacksOf(bool withSocketOption, Action<nint> close) => new()
    {
        SocketOption = withSocketOption ? (_, _) => SocketOptionResult.Ok : null,
        CloseSocket = socket =>
        {
            close(socket.Handle);
            return 0;
        },
    };

    private static SocketCallbackConnector CreateReal(EasyCallbackOptions callbacks) =>
        new(new TcpConnector(new LoopbackResolver(), new TcpDialer(), new PassThroughTlsProvider(), TimeProvider.System), callbacks, new CurlSocketHandles(), TimeProvider.System);

    private static SocketCallbackConnector Create(IConnector inner, Action<nint> close) =>
        new(inner, CallbacksOf(withSocketOption: false, close), new CurlSocketHandles(), TimeProvider.System);

    private static ConnectTarget TargetOf(Socket listener) => new("127.0.0.1", ((IPEndPoint)listener.LocalEndPoint!).Port, UseTls: false);

    private static void CloseSocket(nint handle) => new SafeSocketHandle(handle, ownsHandle: true).Dispose();

    private static Socket Listen()
    {
        Socket listener = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        return listener;
    }

    private sealed class LoopbackResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
    }

    /// <summary>A connector that runs <paramref name="use" /> on the target's opener, then answers with <paramref name="answer" />.</summary>
    private sealed class OpenerUsingConnector(Action<ITcpSocketOpener> use, Func<ConnectResult> answer) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            use(target.SocketOpener!);
            return ValueTask.FromResult(answer());
        }
    }
}

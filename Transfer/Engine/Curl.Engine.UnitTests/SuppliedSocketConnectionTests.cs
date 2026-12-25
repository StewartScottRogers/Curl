using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// ADR-1652: under an <see cref="EngineDialing" />, a socket number the open-socket callback returns that
/// <see cref="EngineDialing.SuppliedSockets" /> names is the transfer's connection, as libcurl connects over the socket
/// <c>CURLOPT_OPENSOCKETFUNCTION</c> returns (upstream lib2313's <c>socketpair</c> end); any other number dials as
/// before, and <c>CURL_SOCKET_BAD</c> still fails with exit 7.
/// </summary>
[TestClass]
public sealed class SuppliedSocketConnectionTests
{
    private const int PairedSocket = 2313;

    private static readonly byte[] Reply = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi");

    [TestMethod]
    public async Task PerformAsync_OpenSocketReturnsASuppliedSocket_TransfersOverItsConnectionWithoutDialing()
    {
        RepliedConnection paired = new(Reply);
        RefusingDialer dialer = new();
        List<nint> closed = [];
        StringBuilder body = new();
        await using ManagedCurlEngine engine = EngineOver(dialer, new SuppliedSockets(PairedSocket, paired));
        await using (IEasyTransfer easy = engine.CreateEasy())
        {
            easy.Options = new EasyOptions
            {
                Network = new EasyNetworkOptions { Url = "http://127.0.0.1:1/" },
                Callbacks = new()
                {
                    OpenSocket = (_, _) => new CurlSocket(PairedSocket),
                    SocketOption = (_, _) => SocketOptionResult.AlreadyConnected,
                    CloseSocket = socket =>
                    {
                        closed.Add(socket.Handle);
                        return 0;
                    },
                    Write = data =>
                    {
                        body.Append(Encoding.ASCII.GetString(data));
                        return data.Length;
                    },
                },
            };

            CurlCode code = await easy.PerformAsync(CancellationToken.None);

            Assert.AreEqual(CurlCode.Ok, code);
        }

        Assert.AreEqual("hi", body.ToString());
        StringAssert.StartsWith(paired.Written.ToString(), "GET / HTTP/1.1\r\nHost: 127.0.0.1:1\r\n");
        Assert.AreEqual(0, dialer.Dials);
        CollectionAssert.AreEqual(new nint[] { PairedSocket }, closed);
    }

    [TestMethod]
    public async Task PerformAsync_OpenSocketReturnsANumberNoSuppliedSocketNames_DialsTheTarget()
    {
        RefusingDialer dialer = new();
        await using ManagedCurlEngine engine = EngineOver(dialer, new SuppliedSockets(PairedSocket, new RepliedConnection(Reply)));
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "http://127.0.0.1:1/" },
            Callbacks = new() { OpenSocket = (_, _) => new CurlSocket(1960) },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.CouldntConnect, code);
        Assert.AreEqual(1, dialer.Dials);
    }

    [TestMethod]
    public async Task PerformAsync_OpenSocketReturnsBad_FailsWithCouldntConnectAndTakesNoSuppliedSocket()
    {
        SuppliedSockets supplied = new(PairedSocket, new RepliedConnection(Reply));
        await using ManagedCurlEngine engine = EngineOver(new RefusingDialer(), supplied);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "http://127.0.0.1:1/" },
            Callbacks = new() { OpenSocket = (_, _) => CurlSocket.Bad },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.CouldntConnect, code);
        Assert.AreEqual(0, supplied.Takes);
    }

    [TestMethod]
    public void AttemptSocketOpener_SuppliedSocketsButNoOpenSocketCallback_ProceedsWithoutAskingThem()
    {
        SuppliedSockets supplied = new(1, new RepliedConnection(Reply));
        SocketCallbackConnector.AttemptSocketOpener opener = new(
            new EasyCallbackOptions { SocketOption = (_, _) => SocketOptionResult.Ok },
            new CurlSocketHandles(),
            suppliesSockets: false,
            supplied);

        TcpSocketOpenDecision decision = opener.Open(new IPEndPoint(IPAddress.Loopback, 1));

        Assert.AreSame(TcpSocketOpenDecision.Proceed, decision);
        Assert.AreEqual(0, supplied.Takes);
    }

    private static ManagedCurlEngine EngineOver(ITcpDialer dialer, ISuppliedSocketConnections supplied)
    {
        LoopbackResolver resolver = new();
        return new(TimeProvider.System, null, dialing: new EngineDialing(dialer, resolver, new UdpDatagramConnector(resolver, TimeProvider.System), SuppliedSockets: supplied));
    }

    /// <summary>One socket number standing for one connection, handed out once.</summary>
    private sealed class SuppliedSockets(nint socket, IConnection connection) : ISuppliedSocketConnections
    {
        private IConnection? left = connection;

        public int Takes { get; private set; }

        public bool TryTakeConnection(nint requested, [NotNullWhen(true)] out IConnection? taken)
        {
            Takes++;
            taken = requested == socket ? left : null;
            left = null;
            return taken is not null;
        }
    }

    /// <summary>A resolver that answers the loopback address.</summary>
    private sealed class LoopbackResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
    }

    /// <summary>A dialer whose every dial is refused, counting the dials.</summary>
    private sealed class RefusingDialer : ITcpDialer
    {
        public int Dials { get; private set; }

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Dials++;
            throw new SocketException((int)SocketError.ConnectionRefused);
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new SocketException((int)SocketError.ConnectionRefused);
    }

    /// <summary>A connection that answers one reply and records what is written to it.</summary>
    private sealed class RepliedConnection(byte[] reply) : IConnection
    {
        private bool answered;

        public StringBuilder Written { get; } = new();

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (answered)
            {
                return ValueTask.FromResult(0);
            }

            answered = true;
            reply.CopyTo(buffer);
            return ValueTask.FromResult(reply.Length);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Written.Append(Encoding.ASCII.GetString(buffer.Span));
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

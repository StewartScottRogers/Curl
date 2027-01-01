using System.Net;
using System.Text;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// BL-6543: a multi handle with <c>CURLMOPT_MAX_HOST_CONNECTIONS</c> N serving many transfers to one keep-alive server
/// keeps and reuses N connections for every N, as libcurl 8.23.0's pool does (<c>cpool_conn_now_idle</c> sizes it to
/// twice the attached transfers and spares an idle connection younger than a second), not only for N up to 5.
/// </summary>
[TestClass]
public sealed class MaxConnectionsPerHostReuseTests
{
    private const int RequestCount = 50;

    [TestMethod]
    [DataRow(1)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(8)]
    [DataRow(10)]
    public async Task PerformAsync_FiftyTransfersToOneKeepAliveServer_OpensExactlyTheCapConnections(int cap)
    {
        KeepAliveServer server = new(requestsHeld: cap);
        await using ManagedCurlEngine engine = new(TimeProvider.System, null, dialing: new EngineDialing(new KeepAliveDialer(server), new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "no udp")));
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Options = multi.Options with { MaxHostConnections = cap };
        List<IEasyTransfer> transfers = [];
        for (int number = 0; number < RequestCount; number++)
        {
            IEasyTransfer easy = engine.CreateEasy();
            easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = $"http://127.0.0.1:9000/f{number}.bin" } };
            transfers.Add(easy);
            multi.Add(easy);
        }

        int finished = await RunToCompletionAsync(multi);

        Assert.AreEqual(RequestCount, finished);
        Assert.AreEqual(cap, server.ConnectionsAccepted);
        Assert.AreEqual(RequestCount, server.RequestsReceived);
    }

    private static async Task<int> RunToCompletionAsync(IMultiTransfer multi)
    {
        int finished = 0;
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(60));
        while (finished < RequestCount)
        {
            await multi.PerformAsync(timeout.Token);
            while (multi.TryReadInfo(out CurlMultiMessage? message, out _))
            {
                Assert.AreEqual(CurlCode.Ok, message.Result);
                multi.Remove(message.Transfer);
                finished++;
            }

            if (finished < RequestCount)
            {
                await multi.PollAsync(Memory<CurlWaitSocket>.Empty, TimeSpan.FromMilliseconds(50), timeout.Token);
            }
        }

        return finished;
    }

    /// <summary>
    /// A keep-alive HTTP/1.1 server in memory: it counts the connections it accepts and the requests it receives, and
    /// answers none until <paramref name="requestsHeld" /> requests have arrived. No transfer can then finish and hand
    /// its connection to a later one before that many are each on a connection of their own, however slow the machine
    /// (BL-7702).
    /// </summary>
    private sealed class KeepAliveServer(int requestsHeld)
    {
        private readonly TaskCompletionSource answering = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int connectionsAccepted;

        private int requestsReceived;

        public int ConnectionsAccepted => Volatile.Read(ref connectionsAccepted);

        public int RequestsReceived => Volatile.Read(ref requestsReceived);

        public IConnection Accept()
        {
            Interlocked.Increment(ref connectionsAccepted);
            return new KeepAliveConnection(ReceiveRequest, answering.Task);
        }

        private void ReceiveRequest()
        {
            if (Interlocked.Increment(ref requestsReceived) == requestsHeld)
            {
                answering.SetResult();
            }
        }
    }

    /// <summary>A dialer whose every dial is a new connection to <paramref name="server" />.</summary>
    private sealed class KeepAliveDialer(KeepAliveServer server) : ITcpDialer
    {
        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new DialedTcpConnection(server.Accept(), new IPEndPoint(IPAddress.Loopback, 50000)));

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            ValueTask.FromResult(server.Accept());
    }

    /// <summary>One server-side connection: each request head written to it is answered with a small keep-alive response, and it never closes.</summary>
    private sealed class KeepAliveConnection(Action requestReceived, Task answering) : IConnection
    {
        private static readonly byte[] Response = Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello");

        private readonly Lock gate = new();

        private readonly StringBuilder unparsed = new();

        private ReadOnlyMemory<byte> unread;

        private TaskCompletionSource? arrived;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (unread.IsEmpty)
                {
                    arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    return new ValueTask<int>(ReadAfterArrivalAsync(buffer, arrived.Task, cancellationToken));
                }

                return ValueTask.FromResult(TakeUnread(buffer));
            }
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                unparsed.Append(Encoding.Latin1.GetString(buffer.Span));
                string text = unparsed.ToString();
                int heads = 0;
                for (int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal); end >= 0; end = text.IndexOf("\r\n\r\n", end + 4, StringComparison.Ordinal))
                {
                    heads++;
                    requestReceived();
                }

                if (heads > 0)
                {
                    unparsed.Clear();
                    _ = AnswerOnceServerAnswersAsync(heads);
                }
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <summary>Answers once the server has started answering.</summary>
        private async Task AnswerOnceServerAnswersAsync(int heads)
        {
            await answering;
            lock (gate)
            {
                unread = Concat(unread, heads);
                arrived?.TrySetResult();
            }
        }

        private async Task<int> ReadAfterArrivalAsync(Memory<byte> buffer, Task arrival, CancellationToken cancellationToken)
        {
            await arrival.WaitAsync(cancellationToken);
            lock (gate)
            {
                return TakeUnread(buffer);
            }
        }

        private int TakeUnread(Memory<byte> buffer)
        {
            int count = Math.Min(unread.Length, buffer.Length);
            unread.Span[..count].CopyTo(buffer.Span);
            unread = unread[count..];
            return count;
        }

        private static ReadOnlyMemory<byte> Concat(ReadOnlyMemory<byte> pending, int responses)
        {
            byte[] joined = new byte[pending.Length + (Response.Length * responses)];
            pending.CopyTo(joined);
            for (int index = 0; index < responses; index++)
            {
                Response.CopyTo(joined, pending.Length + (index * Response.Length));
            }

            return joined;
        }
    }
}

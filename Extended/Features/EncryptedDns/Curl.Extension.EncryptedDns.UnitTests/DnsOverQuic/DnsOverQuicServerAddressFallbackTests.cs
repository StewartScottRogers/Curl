using System.Net;
using System.Net.Sockets;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Quic;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// A DNS-over-QUIC server named by a host with several addresses (<c>localhost</c>: <c>::1</c> and <c>127.0.0.1</c>)
/// is asked at a later address when an earlier one's UDP port is closed (BL-7266). Each case runs as Windows reports a
/// closed port, to any socket, and as Linux and macOS do, only to a connected one.
/// </summary>
[TestClass]
public sealed class DnsOverQuicServerAddressFallbackTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private static readonly IPAddress Answered = IPAddress.Parse("192.0.2.1");

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "Windows")]
    [DataRow(true, DisplayName = "Linux and macOS")]
    public async Task ResolveAsync_TheFirstServerAddressRefuses_GivesTheSecondsAnswer(bool reportsOnlyToAConnectedSocket)
    {
        using QuicTestServer server = DnsOverQuicResolverTests.DoqServer();
        DoqTestChannel answering = new(server) { Answer = DnsOverQuicResolverTests.Answering };
        RefusingFirstAddressChannel refusing = new(reportsOnlyToAConnectedSocket);
        List<IPAddress> opened = [];
        DnsOverQuicResolverHook hook = new(new DnsOverQuicServer("localhost"), new TlsClientOptions { Insecure = true })
        {
            OpenChannel = endPoint =>
            {
                opened.Add(endPoint.Address);
                return endPoint.Address.Equals(IPAddress.IPv6Loopback) ? refusing : answering;
            },
        };

        IReadOnlyList<IPAddress> addresses = await hook.ResolverOver(new BothLoopbackAddresses()).ResolveAsync("example.com", CancellationToken.None);

        CollectionAssert.Contains(addresses.ToArray(), Answered);
        CollectionAssert.AreEqual(new[] { IPAddress.IPv6Loopback, IPAddress.Loopback }, opened);
    }

    private sealed class BothLoopbackAddresses : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.IPv6Loopback, IPAddress.Loopback]);
    }

    /// <summary>A closed port on <c>::1</c>: the refusal arrives on the receive, on Linux only once the socket is connected.</summary>
    private sealed class RefusingFirstAddressChannel(bool reportsOnlyWhenConnected) : IDatagramChannel
    {
        private bool connected;

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.IPv6Loopback, 853);

        public void ConnectToServer() => connected = true;

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;

        public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (connected || !reportsOnlyWhenConnected)
            {
                throw new SocketException((int)SocketError.ConnectionRefused);
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

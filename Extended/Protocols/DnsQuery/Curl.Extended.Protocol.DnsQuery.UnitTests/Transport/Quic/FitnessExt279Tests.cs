using System.Net;
using System.Net.Sockets;
using Curl.Extended.Protocol.DnsQuery.Transport.Quic;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Quic;

/// <summary>
/// Pins EXT-279 (BL-7179): DNS over QUIC passes over an address whose UDP port is closed for the name's next one, and
/// with none left fails with the refusal (exit 7). Each case runs as Windows reports a closed port, to any socket, and
/// as Linux and macOS do, only to a connected one.
/// </summary>
[TestClass]
public sealed class FitnessExt279Tests
{
    private const int HangTimeoutMilliseconds = 30_000;

    private static readonly byte[] Query = new DnsWire().Header(0x1234, 0x0100, 1, 0, 0, 0).Question(DnsWire.Name("example.com"), 1, 1).ToArray();
    private static readonly IPAddress[] Addresses = [IPAddress.IPv6Loopback, IPAddress.Loopback];

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "Windows")]
    [DataRow(true, DisplayName = "Linux and macOS")]
    public async Task ExchangeAsync_TheFirstAddressRefusesAndTheSecondAnswers_GivesTheSecondsAnswer(bool reportsOnlyToAConnectedSocket)
    {
        using var server = DnsQuicTransportTests.DoqServer();
        DoqTestChannel answering = new(server) { Answer = DnsQuicTransportTests.Answering };
        RefusingChannel refusing = new(IPAddress.IPv6Loopback, reportsOnlyToAConnectedSocket);
        AddressConnector connector = new(Addresses, refusing, answering);

        byte[] answer = await Transport(connector).ExchangeAsync("localhost", 853, Query, Context());

        Assert.AreEqual(0x1234, (answer[0] << 8) | answer[1]);
        CollectionAssert.AreEqual(new[] { ("localhost", 853), ("127.0.0.1", 853) }, connector.Opened);
        Assert.IsTrue(refusing.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "Windows")]
    [DataRow(true, DisplayName = "Linux and macOS")]
    public async Task ExchangeAsync_EveryAddressRefuses_ThrowsTheFirstRefusal(bool reportsOnlyToAConnectedSocket)
    {
        RefusingChannel first = new(IPAddress.IPv6Loopback, reportsOnlyToAConnectedSocket);
        RefusingChannel second = new(IPAddress.Loopback, reportsOnlyToAConnectedSocket);
        AddressConnector connector = new(Addresses, first, second);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 853, Query, Context()));

        Assert.AreSame(first.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
        Assert.IsTrue(second.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_TheNextAddressCannotBeOpened_ThrowsTheFirstRefusal()
    {
        RefusingChannel refusing = new(IPAddress.IPv6Loopback, reportsOnlyWhenConnected: true);
        AddressConnector connector = new(Addresses, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 853, Query, Context()));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
    }

    private static DnsQuicTransport Transport(IDatagramConnector connector) => new(connector, new HandshakingTlsProvider());

    private static TransferContext Context() => new() { Url = CurlUrl.Parse("dns://localhost/example.com"), Output = new MemoryStream(), TimeProvider = TimeProvider.System };

    /// <summary>The port-unreachable refusal a connector's channel throws as its own <see cref="SocketException" /> subclass.</summary>
    private sealed class RefusalAtAddress() : SocketException((int)SocketError.ConnectionRefused);

    /// <summary>Gives the channels it was handed in order, with the addresses it was told; once they are used up, an open fails.</summary>
    private sealed class AddressConnector(IReadOnlyList<IPAddress> addresses, params IDatagramChannel[] channels) : IDatagramConnector
    {
        private int next;

        public List<(string Host, int Port)> Opened { get; } = [];

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Opened.Add((host, port));
            return ValueTask.FromResult(next >= channels.Length
                ? DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "no more channels")
                : DatagramOpenResult.Opened(channels[next++]).WithResolution(new DatagramResolution(host, port, addresses, false)));
        }
    }

    /// <summary>
    /// A channel to an address whose port is closed. It reports the refusal on a receive, or, when
    /// <paramref name="reportsOnlyWhenConnected" /> is set, only once connected, staying silent otherwise.
    /// </summary>
    private sealed class RefusingChannel(IPAddress address, bool reportsOnlyWhenConnected) : IDatagramChannel
    {
        private bool isConnected;

        public RefusalAtAddress Refusal { get; } = new();

        public bool IsDisposed { get; private set; }

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(address, 853);

        public void ConnectToServer() => isConnected = true;

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public async ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (isConnected || !reportsOnlyWhenConnected)
            {
                throw Refusal;
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new DatagramReceived(0, ServerEndPoint);
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}

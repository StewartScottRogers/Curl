using System.Net;
using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>
/// Pins EXT-197: <c>webtransport://localhost</c> resolves to <c>::1</c> first, and a server that listens on IPv4 only
/// refuses there with an ICMP port unreachable, so the dial goes on to the next resolved address, <c>127.0.0.1</c>, as
/// <c>coap://</c> does; with no address left the first refusal ends it.
/// </summary>
[TestClass]
public sealed class FitnessExt197Tests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private static readonly WebTransportRequest Request = new("localhost", 4433, "localhost:4433", "/", WebTransportMode.Bidirectional, ReadOnlyMemory<byte>.Empty);

    private static readonly IPAddress[] LocalhostAddresses = [IPAddress.IPv6Loopback, IPAddress.Loopback];

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_TheFirstAddressRefusesAndTheSecondAnswers_ConnectsToTheSecond()
    {
        using QuicTestServer server = new();
        RefusingChannel refusing = new();
        AddressConnector connector = new(LocalhostAddresses, refusing, new QuicTestChannel(server));

        await using IMultiplexedConnection connection = await Dialer(connector).DialAsync(Request, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { ("localhost", 4433), ("127.0.0.1", 4433) }, connector.Opened);
        Assert.IsTrue(refusing.IsConnected);
        Assert.IsTrue(refusing.IsDisposed);
        Assert.AreEqual("h3", connection.ApplicationProtocol);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_EveryAddressRefuses_ThrowsTheFirstRefusal()
    {
        RefusingChannel first = new();
        RefusingChannel second = new();
        AddressConnector connector = new(LocalhostAddresses, first, second);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () => await Dialer(connector).DialAsync(Request, CancellationToken.None));

        Assert.AreSame(first.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
        Assert.IsTrue(second.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_TheResolutionIsUnknown_TheRefusalEscapesWithoutAnotherOpen()
    {
        RefusingChannel refusing = new();
        AddressConnector connector = new(null, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () => await Dialer(connector).DialAsync(Request, CancellationToken.None));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(1, connector.Opened);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_TheNextAddressCannotBeOpened_ThrowsTheFirstRefusal()
    {
        RefusingChannel refusing = new();
        AddressConnector connector = new(LocalhostAddresses, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () => await Dialer(connector).DialAsync(Request, CancellationToken.None));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
    }

    private static WebTransportQuicDialer Dialer(IDatagramConnector connector) =>
        new(connector, host => new TlsProviderCertificateVerifier(new AcceptingTlsProvider(), host), TimeProvider.System);

    /// <summary>The port-unreachable refusal a connector's channel throws as its own <see cref="SocketException" /> subclass.</summary>
    private sealed class RefusalAtAddress() : SocketException((int)SocketError.ConnectionReset);

    /// <summary>Gives the channels it was handed in order, with the resolution it was told; once they are used up, an open fails.</summary>
    private sealed class AddressConnector(IReadOnlyList<IPAddress>? addresses, params IDatagramChannel[] channels) : IDatagramConnector
    {
        private int next;

        public List<(string Host, int Port)> Opened { get; } = [];

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Opened.Add((host, port));
            if (next >= channels.Length)
            {
                return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "no more channels"));
            }

            DatagramOpenResult opened = DatagramOpenResult.Opened(channels[next++]);
            return ValueTask.FromResult(addresses is null ? opened : opened.WithResolution(new DatagramResolution(host, port, addresses, false)));
        }
    }

    /// <summary>A channel to the first resolved address whose port is closed: the first receive fails with a port-unreachable refusal.</summary>
    private sealed class RefusingChannel : IDatagramChannel
    {
        public RefusalAtAddress Refusal { get; } = new();

        public bool IsConnected { get; private set; }

        public bool IsDisposed { get; private set; }

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.IPv6Loopback, 4433);

        public void ConnectToServer() => IsConnected = true;

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromException<DatagramReceived>(Refusal);

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}

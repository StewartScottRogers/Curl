using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Coap;

/// <summary>
/// Pins EXT-168: <c>coap://localhost</c> and <c>coaps://localhost</c> resolve to <c>::1</c> first, and a server that
/// listens on IPv4 only refuses there with an ICMP port unreachable, so the request goes on to the next resolved
/// address, <c>127.0.0.1</c>, as the port's TCP extended protocols do; with no address left the first refusal ends it.
/// </summary>
[TestClass]
public sealed class FitnessExt168Tests
{
    private static readonly byte[] Hello = Encoding.ASCII.GetBytes("hello");

    private static readonly IPAddress[] LocalhostAddresses = [IPAddress.IPv6Loopback, IPAddress.Loopback];

    [TestMethod]
    public async Task ExecuteAsync_TheFirstAddressRefusesAndTheSecondAnswers_WritesTheSecondsResponse()
    {
        var refusing = new RefusingChannel(IPAddress.IPv6Loopback);
        var answering = new ScriptedDatagramChannel((_, sent) => [Piggybacked(sent)]) { ServerEndPoint = new IPEndPoint(IPAddress.Loopback, 5683) };
        var connector = new AddressConnector(LocalhostAddresses, refusing, answering);
        var output = new MemoryStream();

        TransferResult result = await Handler(connector).ExecuteAsync(Context("coap://localhost/smoke", output));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Hello, output.ToArray());
        CollectionAssert.AreEqual(new[] { ("localhost", 5683), ("127.0.0.1", 5683) }, connector.Opened);
        Assert.IsTrue(refusing.IsDisposed);
        Assert.IsTrue(answering.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecureRequestIsRefusedAtEveryAddress_TriesBothAddressesOnTheSecurePort()
    {
        var refusing = new RefusingChannel(IPAddress.IPv6Loopback);
        var next = new RefusingChannel(IPAddress.Loopback);
        var connector = new AddressConnector(LocalhostAddresses, refusing, next);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Handler(connector).ExecuteAsync(Context("coaps://localhost/smoke", new MemoryStream())));

        Assert.AreSame(refusing.Refusal, thrown);
        CollectionAssert.AreEqual(new[] { ("localhost", 5684), ("127.0.0.1", 5684) }, connector.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_EveryAddressRefuses_ThrowsTheFirstRefusal()
    {
        var first = new RefusingChannel(IPAddress.IPv6Loopback);
        var second = new RefusingChannel(IPAddress.Loopback);
        var connector = new AddressConnector(LocalhostAddresses, first, second);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Handler(connector).ExecuteAsync(Context("coap://localhost/smoke", new MemoryStream())));

        Assert.AreSame(first.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
        Assert.IsTrue(second.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheChannelAlreadyMovedOnToTheLastAddress_DoesNotTryAddressesAgain()
    {
        var refusing = new RefusingChannel(IPAddress.Loopback);
        var connector = new AddressConnector(LocalhostAddresses, refusing);

        await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Handler(connector).ExecuteAsync(Context("coap://localhost/smoke", new MemoryStream())));

        Assert.HasCount(1, connector.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheResolutionIsUnknown_TheRefusalEscapesUnchanged()
    {
        var refusing = new RefusingChannel(IPAddress.IPv6Loopback);
        var connector = new AddressConnector(null, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Handler(connector).ExecuteAsync(Context("coap://localhost/smoke", new MemoryStream())));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(1, connector.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheNextAddressCannotBeOpened_ThrowsTheFirstRefusal()
    {
        var refusing = new RefusingChannel(IPAddress.IPv6Loopback);
        var connector = new AddressConnector(LocalhostAddresses, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Handler(connector).ExecuteAsync(Context("coap://localhost/smoke", new MemoryStream())));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionReset, true)]
    [DataRow(SocketError.ConnectionRefused, true)]
    [DataRow(SocketError.TimedOut, false)]
    public void IsPortUnreachable_ASubclassedSocketException_IsOnlyTrueForARefusal(SocketError error, bool expected)
    {
        Assert.AreEqual(expected, DatagramAddressWalk.IsPortUnreachable(new RefusalAtAddress(error)));
    }

    [TestMethod]
    public void IsPortUnreachable_APlainSocketException_IsFalse()
    {
        Assert.IsFalse(DatagramAddressWalk.IsPortUnreachable(new SocketException((int)SocketError.ConnectionReset)));
    }

    [TestMethod]
    public void Next_AfterARefusalAtTheFirstAddress_GivesTheSecondThenNothing()
    {
        var walk = new DatagramAddressWalk(Resolution(LocalhostAddresses));

        walk.Refused(new IPEndPoint(IPAddress.IPv6Loopback, 5683));

        Assert.AreEqual(IPAddress.Loopback, walk.Next());
        Assert.IsNull(walk.Next());
    }

    [TestMethod]
    public void Next_AfterARefusalAtTheLastAddress_GivesNothing()
    {
        var walk = new DatagramAddressWalk(Resolution(LocalhostAddresses));

        walk.Refused(new IPEndPoint(IPAddress.Loopback, 5683));

        Assert.IsNull(walk.Next());
    }

    [TestMethod]
    public void Next_AfterARefusalAtAnEndPointThatIsNoAddress_KeepsEveryAddress()
    {
        var walk = new DatagramAddressWalk(Resolution(LocalhostAddresses));

        walk.Refused(new DnsEndPoint("localhost", 5683));

        Assert.AreEqual(IPAddress.IPv6Loopback, walk.Next());
    }

    [TestMethod]
    public void Next_WithNoResolution_GivesNothing()
    {
        Assert.IsNull(new DatagramAddressWalk(null).Next());
    }

    private static DatagramResolution Resolution(IReadOnlyList<IPAddress> addresses) => new("localhost", 5683, addresses, false);

    private static byte[] Piggybacked(CoapMessage request) =>
        CoapMessageEncoding.Encode(new CoapMessage(CoapMessageType.Acknowledgement, CoapCode.Content, request.MessageId, request.Token, [], Hello));

    private static CoapProtocolHandler Handler(IDatagramConnector connector) =>
        new(connector, length => new byte[length], new Dtls.Handshake.TrustSettingTlsProvider(insecure: true));

    private static TransferContext Context(string url, Stream output) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = output,
        Http = new HttpRequestOptions(),
        TimeProvider = new ImmediateTimeProvider(),
    };

    /// <summary>The port-unreachable refusal a connector's channel throws as its own <see cref="SocketException" /> subclass.</summary>
    private sealed class RefusalAtAddress(SocketError error = SocketError.ConnectionReset) : SocketException((int)error);

    /// <summary>Gives the channels it was handed in order, one per open, and the resolution it was told, for a host or an address literal alike; once they are used up, an open fails.</summary>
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
            return ValueTask.FromResult(addresses is null ? opened : opened.WithResolution(Resolution(addresses)));
        }
    }

    /// <summary>A channel to one address whose port is closed: the first receive fails with a port-unreachable refusal.</summary>
    private sealed class RefusingChannel(IPAddress address) : IDatagramChannel
    {
        public RefusalAtAddress Refusal { get; } = new();

        public bool IsDisposed { get; private set; }

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(address, 5683);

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

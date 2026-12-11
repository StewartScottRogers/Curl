using System.Net;
using System.Net.Sockets;
using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport.Udp;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests;

/// <summary>
/// Pins EXT-197: <c>dns://localhost</c> resolves to <c>::1</c> first, and a server that listens on IPv4 only refuses
/// there with an ICMP port unreachable, so the query goes on to the next resolved address, <c>127.0.0.1</c>, as
/// <c>coap://</c> does; with no address left the first refusal ends it.
/// </summary>
[TestClass]
public sealed class FitnessExt197Tests
{
    private static readonly byte[] Query = new DnsWire().Header(0x1234, 0x0100, 1, 0, 0, 0).Question(DnsWire.Name("example.com"), 1, 1).ToArray();
    private static readonly byte[] Answer = DnsWire.SingleAnswer(1, [192, 0, 2, 1]);
    private static readonly IPAddress[] LocalhostAddresses = [IPAddress.IPv6Loopback, IPAddress.Loopback];

    [TestMethod]
    public async Task ExchangeAsync_TheFirstAddressRefusesAndTheSecondAnswers_GivesTheSecondsAnswer()
    {
        RefusingChannel refusing = new(IPAddress.IPv6Loopback);
        AnsweringChannel answering = new();
        AddressConnector connector = new(LocalhostAddresses, refusing, answering);

        byte[] answer = await Transport(connector).ExchangeAsync("localhost", 53, Query, Context());

        CollectionAssert.AreEqual(Answer, answer);
        CollectionAssert.AreEqual(new[] { ("localhost", 53), ("127.0.0.1", 53) }, connector.Opened);
        Assert.IsTrue(refusing.IsConnected);
        Assert.IsTrue(refusing.IsDisposed);
        Assert.IsTrue(answering.IsConnected);
        Assert.IsTrue(answering.IsDisposed);
    }

    [TestMethod]
    public async Task ExchangeAsync_EveryAddressRefuses_ThrowsTheFirstRefusal()
    {
        RefusingChannel first = new(IPAddress.IPv6Loopback);
        RefusingChannel second = new(IPAddress.Loopback);
        AddressConnector connector = new(LocalhostAddresses, first, second);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 53, Query, Context()));

        Assert.AreSame(first.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
        Assert.IsTrue(second.IsDisposed);
    }

    [TestMethod]
    public async Task ExchangeAsync_TheResolutionIsUnknown_TheRefusalEscapesWithoutAnotherOpen()
    {
        RefusingChannel refusing = new(IPAddress.IPv6Loopback);
        AddressConnector connector = new(null, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 53, Query, Context()));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(1, connector.Opened);
    }

    [TestMethod]
    public async Task ExchangeAsync_TheNextAddressCannotBeOpened_ThrowsTheFirstRefusal()
    {
        RefusingChannel refusing = new(IPAddress.IPv6Loopback);
        AddressConnector connector = new(LocalhostAddresses, refusing);

        RefusalAtAddress thrown = await Assert.ThrowsExactlyAsync<RefusalAtAddress>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 53, Query, Context()));

        Assert.AreSame(refusing.Refusal, thrown);
        Assert.HasCount(2, connector.Opened);
    }

    [TestMethod]
    public async Task ExchangeAsync_ConnectingTheSocketFails_FailsWithExit55AndTheSocketErrorsWords()
    {
        var error = new SocketException((int)SocketError.ConnectionReset);
        AddressConnector connector = new(null, new RefusingChannel(IPAddress.IPv6Loopback) { ConnectFailure = error });

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () =>
            await Transport(connector).ExchangeAsync("localhost", 53, Query, Context()));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        StringAssert.StartsWith(failure.Message, "Send failure: ");
    }

    private static DnsUdpTransport Transport(IDatagramConnector connector) => new(connector, new UnusedFallback());

    private static TransferContext Context() => new() { Url = CurlUrl.Parse("dns://localhost/example.com"), Output = new MemoryStream(), TimeProvider = new ImmediateTimeProvider() };

    /// <summary>The port-unreachable refusal a connector's channel throws as its own <see cref="SocketException" /> subclass.</summary>
    private sealed class RefusalAtAddress() : SocketException((int)SocketError.ConnectionReset);

    private sealed class UnusedFallback : IDnsQueryTransport
    {
        public int DefaultPort => 53;

        public ValueTask<byte[]> ExchangeAsync(string host, int port, byte[] query, ITransferContext context) =>
            throw new InvalidOperationException("The answer is not truncated.");
    }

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
    private class RefusingChannel(IPAddress address) : IDatagramChannel
    {
        public RefusalAtAddress Refusal { get; } = new();

        public SocketException? ConnectFailure { get; init; }

        public bool IsConnected { get; private set; }

        public bool IsDisposed { get; private set; }

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(address, 53);

        public void ConnectToServer()
        {
            IsConnected = true;
            if (ConnectFailure is not null)
            {
                throw ConnectFailure;
            }
        }

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public virtual ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromException<DatagramReceived>(Refusal);

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>A channel to the second resolved address, which answers the query.</summary>
    private sealed class AnsweringChannel() : RefusingChannel(IPAddress.Loopback)
    {
        public override ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Answer.CopyTo(buffer);
            return ValueTask.FromResult(new DatagramReceived(Answer.Length, ServerEndPoint));
        }
    }
}

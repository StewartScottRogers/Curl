using System.Buffers.Binary;
using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;
using Curl.Quic;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// Checks <see cref="DnsOverQuicResolver" /> against RFC 9250 over an in-memory QUIC server on a fake datagram
/// channel: ALPN <c>doq</c> and port 853 (section 4.1.1), one client bidirectional stream per query ended with FIN
/// (section 4.2), Message ID 0 (section 4.2.1), the two-octet length prefix (section 4.2), and closing with
/// DOQ_NO_ERROR or DOQ_PROTOCOL_ERROR (sections 4.3 and 4.5).
/// </summary>
[TestClass]
public sealed class DnsOverQuicResolverTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    public TestContext TestContext { get; set; } = null!;

    private static readonly DnsOverQuicServer Server = new("dns.example");

    private static readonly IPAddress V6 = IPAddress.Parse("2001:db8::1");

    private static readonly IPAddress V4 = IPAddress.Parse("192.0.2.1");

    [TestMethod]
    public void CreateQuicSettings_Rfc9250Section4_1_1_OffersOnlyTheDoqToken()
    {
        QuicClientSettings settings = DnsOverQuicResolver.CreateQuicSettings(new DnsOverQuicServer("dns.example", TlsServerName: "resolver.example"));

        CollectionAssert.AreEqual(new[] { "doq" }, settings.Tls.ApplicationProtocols.ToArray());
        Assert.AreEqual("resolver.example", settings.Tls.ServerName);
    }

    [TestMethod]
    public void DnsOverQuicServer_Rfc9250Section4_1_1_DefaultsToPort853()
    {
        DnsOverQuicServer server = new("dns.example");

        Assert.AreEqual(853, server.Port);
        Assert.AreEqual("dns.example", server.AuthenticationName);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_1_1_OpensTheChannelToPort853AndNegotiatesDoq()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = Answering };
        FakeDatagramConnector connector = new(channel);

        IReadOnlyList<IPAddress> addresses = await Resolver(connector).ResolveAsync("example.com", CancellationToken.None);

        Assert.AreEqual(("dns.example", 853), connector.Opens.Single());
        Assert.IsTrue(server.ClientFinishedReceived);
        CollectionAssert.AreEqual(new[] { V6, V4 }, addresses.ToArray());
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_2_SendsEachQueryOnItsOwnClientBidirectionalStreamEndedWithFin()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = Answering };

        await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        CollectionAssert.AreEquivalent(new ulong[] { 0, 4 }, channel.Queries.Select(query => query.StreamId).ToArray());
        foreach ((_, byte[] query) in channel.Queries)
        {
            Assert.AreEqual(query.Length - 2, BinaryPrimitives.ReadUInt16BigEndian(query), "two-octet length prefix");
            Assert.AreEqual(0, BinaryPrimitives.ReadUInt16BigEndian(query.AsSpan(2)), "Message ID 0 (section 4.2.1)");
        }

        CollectionAssert.AreEquivalent(new ushort[] { 28, 1 }, channel.Queries.Select(query => QuestionType(query.Query)).ToArray());
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_AQueryRetransmittedBeforeItsAnswer_IsRecordedOnce()
    {
        using QuicTestServer server = DoqServer();
        List<ulong> asked = [];
        DoqTestChannel channel = new(server)
        {
            // No answer the first time stream 0, the oldest unacknowledged, finishes: the probe timeout sends it again.
            Answer = (id, query) =>
            {
                asked.Add(id);
                return id == 0 && asked.Count(seen => seen == id) == 1 ? [] : Answering(id, query);
            },
        };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { V6, V4 }, addresses.ToArray());
        Assert.IsGreaterThan(2, asked.Count, "a query was sent again");
        CollectionAssert.AreEquivalent(new ulong[] { 0, 4 }, channel.Queries.Select(query => query.StreamId).ToArray());
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_3_ClosesTheConnectionWithDoqNoError()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = Answering };

        await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsNotNull(channel.Close);
        Assert.IsNull(channel.Close.FrameType, "an application CONNECTION_CLOSE");
        Assert.AreEqual((ulong)DnsOverQuicResolver.NoError, channel.Close.ErrorCode);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_ServerPortUnreachable_FindsNoAddressesSoCurlExitsSixInsteadOfSeven()
    {
        RefusingChannel channel = new();

        DnsOverQuicResolver resolver = Resolver(new FakeDatagramConnector(channel));

        IReadOnlyList<IPAddress> addresses = await resolver.ResolveAsync("example.com", CancellationToken.None);
        ConnectResult result = await new Curl.Networking.TcpConnector(resolver, new NeverDialingTcpDialer(), new UnusedTlsProvider(), TimeProvider.System)
            .ConnectAsync(new ConnectTarget("example.com", 80, UseTls: false), CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.IsTrue(channel.Refused);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreNotEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    private sealed class NeverDialingTcpDialer : Curl.Networking.ITcpDialer
    {
        public ValueTask<Curl.Networking.DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No address was resolved, so nothing may be dialled.");

        public ValueTask<Curl.Networking.DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No address was resolved, so nothing may be dialled.");

        public ValueTask<IConnection> DialUnixSocketAsync(Curl.Networking.UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No address was resolved, so nothing may be dialled.");
    }

    private sealed class UnusedTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No TLS is used for a plain connection.");
    }

    private sealed class RefusingChannel : IDatagramChannel
    {
        public bool Refused { get; private set; }

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 853);

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
        {
            Refused = true;
            throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset);
        }

        public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromCanceled<DatagramReceived>(cancellationToken);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_2_1_AnswerWithANonZeroMessageId_ClosesWithDoqProtocolError()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = (id, query) => AnswerFrames(id, Prefixed(WithId(Response(query), 7))) };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.AreEqual((ulong)DnsOverQuicResolver.ProtocolError, channel.Close!.ErrorCode);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_2_AnswerWithoutItsLengthPrefix_ClosesWithDoqProtocolError()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = (id, query) => AnswerFrames(id, Response(query)) };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.AreEqual((ulong)DnsOverQuicResolver.ProtocolError, channel.Close!.ErrorCode);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_Rfc9250Section4_2_AnswerShorterThanAPrefixAndAnId_ClosesWithDoqProtocolError()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = (id, _) => AnswerFrames(id, [0x00, 0x01, 0x00]) };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.AreEqual((ulong)DnsOverQuicResolver.ProtocolError, channel.Close!.ErrorCode);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_ServerResetsAQueryStream_ReturnsNoAddresses()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = (id, _) => [new QuicResetStreamFrame(id, (ulong)DnsOverQuicResolver.ProtocolError, 0)] };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_HandshakeFails_ReturnsNoAddressesAndSendsNoQuery()
    {
        using QuicTestServer server = new() { CloseAfterClientHello = 0x0a };
        DoqTestChannel channel = new(server) { Answer = Answering };

        IReadOnlyList<IPAddress> addresses = await Resolver(new FakeDatagramConnector(channel)).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.IsEmpty(channel.Queries);
    }

    [TestMethod]
    public async Task ResolveAsync_ChannelCannotBeOpened_ReturnsNoAddresses()
    {
        FakeDatagramConnector connector = new(null);

        IReadOnlyList<IPAddress> addresses = await Resolver(connector).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.HasCount(1, connector.Opens);
    }

    [TestMethod]
    public async Task ResolveAsync_AddressLiteral_ReturnsItWithoutOpeningAChannel()
    {
        FakeDatagramConnector connector = new(null);

        IReadOnlyList<IPAddress> addresses = await Resolver(connector).ResolveAsync("[2001:db8::1]", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { V6 }, addresses.ToArray());
        Assert.IsEmpty(connector.Opens);
    }

    [TestMethod]
    public async Task ResolveAsync_NameDnsCannotCarry_ReturnsNoAddressesWithoutOpeningAChannel()
    {
        FakeDatagramConnector connector = new(null);

        IReadOnlyList<IPAddress> addresses = await Resolver(connector).ResolveAsync("a..example", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.IsEmpty(connector.Opens);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_ACertificateCheckRefusesTheServer_ReturnsNoAddressesAndSendsNoQuery()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = Answering };
        CheckHook hook = new("DANE: no TLSA record matches");

        IReadOnlyList<IPAddress> addresses = await CheckedResolver(channel, hook).ResolveAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.IsEmpty(channel.Queries);
        Assert.AreEqual(("dns.example", (int?)853, ServerTransport.Udp), hook.Given);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ResolveAsync_EveryCertificateCheckLetsTheServerStand_ReturnsItsAddresses()
    {
        using QuicTestServer server = DoqServer();
        DoqTestChannel channel = new(server) { Answer = Answering };
        CheckHook hook = new(null);

        IReadOnlyList<IPAddress> addresses = await CheckedResolver(channel, hook).ResolveAsync("example.com", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { V6, V4 }, addresses.ToArray());
        Assert.IsNotNull(hook.Given);
    }

    private static DnsOverQuicResolver Resolver(FakeDatagramConnector connector) =>
        new(connector, new AcceptingTlsProvider(), Server, TimeProvider.System);

    private static DnsOverQuicResolver CheckedResolver(DoqTestChannel channel, CheckHook hook) =>
        new(new FakeDatagramConnector(channel), CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook]).TlsProviderOver(new AcceptingTlsProvider()), Server, TimeProvider.System);

    internal static QuicTestServer DoqServer() => new()
    {
        ApplicationProtocol = DnsOverQuicResolver.ApplicationProtocol,
        ConfigureTransportParameters = parameters => parameters with
        {
            InitialMaxStreamDataBidiLocal = 1 << 16,
            InitialMaxStreamDataBidiRemote = 1 << 16,
            InitialMaxStreamsBidi = 8,
        },
    };

    // Answers each query with one record of the type it asked for, length-prefixed, then FIN.
    internal static QuicFrame[] Answering(ulong streamId, byte[] query) => AnswerFrames(streamId, Prefixed(Response(query)));

    private static QuicFrame[] AnswerFrames(ulong streamId, byte[] bytes) => [new QuicStreamFrame(streamId, 0, bytes, IsFin: true)];

    private static ushort QuestionType(byte[] prefixedQuery) => BinaryPrimitives.ReadUInt16BigEndian(prefixedQuery.AsSpan(prefixedQuery.Length - 4));

    // The query's message turned into a response with one answer record whose owner points at the question.
    private static byte[] Response(byte[] prefixedQuery)
    {
        byte[] message = prefixedQuery[2..];
        ushort type = QuestionType(prefixedQuery);
        byte[] data = type == 28 ? V6.GetAddressBytes() : V4.GetAddressBytes();
        byte[] record = [0xC0, 0x0C, (byte)(type >> 8), (byte)type, 0x00, 0x01, 0x00, 0x00, 0x0E, 0x10, 0x00, (byte)data.Length, .. data];
        byte[] response = [.. message, .. record];
        response[2] = 0x81;
        response[3] = 0x80;
        response[7] = 0x01;
        return response;
    }

    private static byte[] WithId(byte[] message, ushort id)
    {
        BinaryPrimitives.WriteUInt16BigEndian(message, id);
        return message;
    }

    private static byte[] Prefixed(byte[] message)
    {
        byte[] prefixed = new byte[2 + message.Length];
        BinaryPrimitives.WriteUInt16BigEndian(prefixed, (ushort)message.Length);
        message.CopyTo(prefixed, 2);
        return prefixed;
    }

    private sealed class CheckHook(string? refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-dane", ExtensionOptionArgument.None, "Test DANE");

        public (string Host, int? Port, ServerTransport Transport)? Given { get; private set; }

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("the transport was dropped");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
        {
            Given = (host, port, transport);
            return ValueTask.FromResult(refusal);
        }
    }
}

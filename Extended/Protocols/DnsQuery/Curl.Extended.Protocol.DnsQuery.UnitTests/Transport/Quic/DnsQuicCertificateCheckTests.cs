using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport.Quic;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;
using Curl.Quic;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Quic;

/// <summary>Pins that a DNS-over-QUIC server is put to the option group's certificate checks before the query is sent (ADR-1695).</summary>
[TestClass]
public sealed class DnsQuicCertificateCheckTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private static readonly byte[] Query = new DnsWire().Header(0x1234, 0x0100, 1, 0, 0, 0).Question(DnsWire.Name("example.com"), 1, 1).ToArray();

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_ACheckRefusesTheChain_FailsWithExit60AndSendsNoQuery()
    {
        using QuicTestServer server = new() { ApplicationProtocol = DnsQuicTransport.ApplicationProtocol };
        DoqTestChannel channel = new(server) { Answer = Unanswered };
        CheckHook hook = new("DANE: no TLSA record matches");

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () => await ExchangeAsync(channel, hook));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure.ExitCode);
        Assert.AreEqual("DANE: no TLSA record matches", failure.Message);
        Assert.IsEmpty(channel.Queries);
        Assert.AreEqual(("dns.example", (int?)8853, ServerTransport.Udp), hook.Given);
        Assert.IsGreaterThan(0, hook.CertificateCount);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_EveryCheckLetsTheChainStand_SendsTheQuery()
    {
        using QuicTestServer server = new()
        {
            ApplicationProtocol = DnsQuicTransport.ApplicationProtocol,
            ConfigureTransportParameters = parameters => parameters with { InitialMaxStreamDataBidiLocal = 1 << 16, InitialMaxStreamDataBidiRemote = 1 << 16, InitialMaxStreamsBidi = 8 },
        };
        DoqTestChannel channel = new(server) { Answer = (id, _) => [new QuicResetStreamFrame(id, 0x2, 0)] };
        CheckHook hook = new(null);

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () => await ExchangeAsync(channel, hook));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode, "the server reset the query it was sent");
        Assert.HasCount(1, channel.Queries);
        Assert.IsNotNull(hook.Given);
    }

    private static QuicFrame[] Unanswered(ulong streamId, byte[] query) => [];

    private static async Task<byte[]> ExchangeAsync(DoqTestChannel channel, CheckHook hook)
    {
        ITlsProvider checking = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook]).TlsProviderOver(new HandshakingTlsProvider());
        TransferContext context = new() { Url = CurlUrl.Parse("dns://dns.example/example.com"), Output = new MemoryStream() };
        return await new DnsQuicTransport(new FakeDatagramConnector(channel), checking).ExchangeAsync("dns.example", 8853, Query, context);
    }

    private sealed class CheckHook(string? refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-dane", ExtensionOptionArgument.None, "Test DANE");

        public (string Host, int? Port, ServerTransport Transport)? Given { get; private set; }

        public int CertificateCount { get; private set; }

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("the transport was dropped");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
        {
            Given = (host, port, transport);
            CertificateCount = peerCertificates.Count;
            return ValueTask.FromResult(refusal);
        }
    }
}

using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>
/// Pins that a <c>webtransport://</c> connection is put to the option group's certificate checks after its QUIC
/// handshake and before anything of the session is sent (ADR-1695).
/// </summary>
[TestClass]
public sealed class WebTransportCertificateCheckTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private const string Url = "webtransport://wt.example:4433/";

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_ACheckRefusesTheChain_FailsWithExit60AndDisposesTheChannelUnreported()
    {
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);
        CheckHook hook = new(() => ValueTask.FromResult<string?>("the chain has no SCT"));

        TransferResult result = await Handler(channel, hook).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("the chain has no SCT", result.ErrorMessage);
        Assert.IsTrue(channel.IsDisposed);
        Assert.AreEqual(("wt.example", (int?)4433, ServerTransport.Tcp), hook.Given);
        Assert.IsGreaterThan(0, hook.CertificateCount);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_ACheckThrows_DisposesTheChannelAndLetsTheExceptionContinue()
    {
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);

        await Assert.ThrowsExactlyAsync<FormatException>(async () =>
            await Handler(channel, new CheckHook(() => throw new FormatException("malformed log list"))).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() }));

        Assert.IsTrue(channel.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_EveryCheckLetsTheChainStand_GivesTheConnection()
    {
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);
        CheckHook hook = new(() => ValueTask.FromResult<string?>(null));
        WebTransportQuicDialer dialer = new(new FakeDatagramConnector(channel), WebTransportProtocolHandler.CertificateVerifierFactory(TlsProviderUnder(hook)), TimeProvider.System);

        await using IMultiplexedConnection connection = await dialer.DialAsync(WebTransportRequest.Of(CurlUrl.Parse(Url), null), CancellationToken.None);

        Assert.AreEqual("h3", connection.ApplicationProtocol);
        Assert.IsNotNull(hook.Given);
        Assert.IsFalse(channel.IsDisposed);
    }

    private static WebTransportProtocolHandler Handler(QuicTestChannel channel, CheckHook hook) =>
        new(new FakeDatagramConnector(channel), TlsProviderUnder(hook));

    private static ITlsProvider TlsProviderUnder(CheckHook hook) =>
        CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook]).TlsProviderOver(new AcceptingTlsProvider());

    private sealed class CheckHook(Func<ValueTask<string?>> refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-sct", ExtensionOptionArgument.None, "Test SCT");

        public (string Host, int? Port, ServerTransport Transport)? Given { get; private set; }

        public int CertificateCount { get; private set; }

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("the transport was dropped");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
        {
            Given = (host, port, transport);
            CertificateCount = peerCertificates.Count;
            return refusal();
        }
    }
}

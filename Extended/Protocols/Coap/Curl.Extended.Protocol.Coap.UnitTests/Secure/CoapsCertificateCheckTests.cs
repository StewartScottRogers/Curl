using System.Text;
using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Dtls.Handshake;
using Curl.Extended.Protocol.Coap.Dtls.TestServer;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Secure;

/// <summary>Pins that a <c>coaps://</c> server is put to the option group's certificate checks before the request is sent (ADR-1695).</summary>
[TestClass]
public sealed class CoapsCertificateCheckTests
{
    [TestMethod]
    [DataRow("coaps://h/a", 5684)]
    [DataRow("coaps://h:7000/a", 7000)]
    public async Task ExecuteAsync_ACheckRefusesTheChain_FailsWithExit60BeforeAnyKeyExchange(string url, int port)
    {
        using DtlsTestServer server = new(DtlsTestServerKeyKind.Ecdsa) { AnswerApplicationData = Hello };
        CheckHook hook = new("the certificate has no SCT");

        TransferResult result = await ExecuteAsync(server, hook, insecure: true, url, new MemoryStream());

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("the certificate has no SCT", result.ErrorMessage);
        Assert.IsFalse(server.HandshakeComplete);
        Assert.IsEmpty(server.ReceivedApplicationData);
        Assert.AreEqual(("h", (int?)port, ServerTransport.Udp), hook.Given);
        Assert.AreEqual(1, hook.CertificateCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_EveryCheckLetsTheChainStand_WritesTheResponse()
    {
        using DtlsTestServer server = new(DtlsTestServerKeyKind.Ecdsa) { AnswerApplicationData = Hello };
        CheckHook hook = new(null);
        var output = new MemoryStream();

        TransferResult result = await ExecuteAsync(server, hook, insecure: true, "coaps://h/a", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.IsNotNull(hook.Given);
    }

    [TestMethod]
    public async Task ExecuteAsync_AChainCurlRefuses_GivesCurlsRefusalWithoutAskingTheCheck()
    {
        using DtlsTestServer server = new(DtlsTestServerKeyKind.Ecdsa) { AnswerApplicationData = Hello };
        CheckHook hook = new(null);

        TransferResult result = await ExecuteAsync(server, hook, insecure: false, "coaps://h/a", new MemoryStream());

        Assert.AreEqual("SSL certificate problem: self-signed certificate", result.ErrorMessage);
        Assert.IsNull(hook.Given);
    }

    private static async Task<TransferResult> ExecuteAsync(DtlsTestServer server, CheckHook hook, bool insecure, string url, Stream output)
    {
        ITlsProvider checking = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook]).TlsProviderOver(new TrustSettingTlsProvider(insecure));
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Opened(new DtlsTestServerChannel(server)));
        return await new CoapProtocolHandler(connector, length => new byte[length], checking)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = output, TimeProvider = new SilentTimeProvider() });
    }

    private static byte[] Hello(byte[] datagram)
    {
        CoapMessage request = CoapMessageEncoding.Decode(datagram);
        return CoapMessageEncoding.Encode(new CoapMessage(CoapMessageType.Acknowledgement, CoapCode.Content, request.MessageId, request.Token, [], "hello"u8.ToArray()));
    }

    private sealed class CheckHook(string? refusal) : ICertificateCheckHook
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
            return ValueTask.FromResult(refusal);
        }
    }
}

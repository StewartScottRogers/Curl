using System.Text;
using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Dtls.Handshake;
using Curl.Extended.Protocol.Coap.Dtls.TestServer;
using Curl.Extended.Protocol.Coap.Dtls.Wire;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Extended.Protocol.Coap.Secure;

/// <summary>
/// Pins that <c>coaps://</c> obeys what the TLS options leave its handshake (ADR-2054): a version or cipher restriction it
/// cannot meet ends the transfer before anything is sent (EXT-348), and <c>--cert</c> is sent or fails it (EXT-349).
/// </summary>
[TestClass]
public sealed class CoapsTlsOptionsTests
{
    private static readonly byte[] Hello = Encoding.ASCII.GetBytes("hello");

    private static readonly ushort[] ServerSchemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.RsaPkcs1Sha256, TlsSignatureScheme.RsaPssRsaeSha256];

    [TestMethod]
    [DataRow(CurlExitCode.SslConnectError, "no TLS 1.2")]
    [DataRow(CurlExitCode.SslCipher, "no such cipher")]
    [DataRow(CurlExitCode.SslCertProblem, "no such certificate")]
    public async Task ExecuteAsync_TheOptionsRuleTheHandshakeOut_FailsWithTheirExitCodeAndSendsNothing(CurlExitCode exitCode, string message)
    {
        using DtlsTestServer server = Server();
        DtlsTestServerChannel channel = new(server);
        var output = new MemoryStream();

        TransferResult result = await ExecuteAsync(channel, output, _ => OwnHandshakeTerms.Refused(exitCode, message));

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.IsEmpty(channel.Sent);
        Assert.AreEqual(0, output.Length);
    }

    // ADR-2065 (BL-7723): what --curves, --sigalgs or the system's settings leave out is not offered, and with nothing the
    // handshake runs left it fails before anything is sent.
    [TestMethod]
    [DataRow((ushort)0x001D, TlsSignatureScheme.EcdsaSecp256r1Sha256, DtlsOffer.GroupRuledOut)]
    [DataRow((ushort)0x0017, TlsSignatureScheme.EcdsaSecp384r1Sha384, DtlsOffer.SignatureSchemesRuledOut)]
    public async Task ExecuteAsync_TheOptionsLeaveNoGroupOrSchemeItRuns_FailsWithExit35AndSendsNothing(ushort group, ushort scheme, string message)
    {
        using DtlsTestServer server = Server();
        DtlsTestServerChannel channel = new(server);

        TransferResult result = await ExecuteAsync(channel, new MemoryStream(), suites => OwnHandshakeTerms.Allowed(suites, _ => null, groups: new OfferedTlsGroups([group], []), signatureSchemes: [scheme]));

        Assert.AreEqual((CurlExitCode.SslConnectError, message), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(channel.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheOptionsLeaveOneSignatureScheme_OffersItAndItsSuitesAlone()
    {
        using DtlsTestServer server = Server();
        DtlsTestServerChannel channel = new(server);

        TransferResult result = await ExecuteAsync(channel, new MemoryStream(), suites => OwnHandshakeTerms.Allowed(suites, _ => null, signatureSchemes: [TlsSignatureScheme.EcdsaSecp256r1Sha256]));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        byte[] hello = channel.Sent.First()[(DtlsRecordHeader.HeaderLength + DtlsHandshakeHeader.HeaderLength)..];
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 4, 0xC0, 0x2B, 0xC0, 0xAE, 1, 0 }, hello[34..44]);
        Assert.IsGreaterThanOrEqualTo(0, hello.AsSpan().IndexOf(new byte[] { 0x00, 0x0D, 0x00, 0x04, 0x00, 0x02, 0x04, 0x03 }), "signature_algorithms lists the one scheme");
    }

    [TestMethod]
    public async Task ExecuteAsync_TheOptionsLeaveOneCipherSuite_OffersThatOneAlone()
    {
        using DtlsTestServer server = Server();
        DtlsTestServerChannel channel = new(server);

        TransferResult result = await ExecuteAsync(channel, new MemoryStream(), _ => OwnHandshakeTerms.Allowed([DtlsClientHello.EcdheEcdsaWithAes128GcmSha256], _ => null));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        byte[] hello = channel.Sent.First()[(DtlsRecordHeader.HeaderLength + DtlsHandshakeHeader.HeaderLength)..];
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 2, 0xC0, 0x2B, 1, 0 }, hello[34..42]);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheServerChoosesASuiteTheOptionsRuleOut_FailsWithExit35()
    {
        using DtlsTestServer server = Server();

        TransferResult result = await ExecuteAsync(new DtlsTestServerChannel(server), new MemoryStream(), _ => OwnHandshakeTerms.Allowed([DtlsClientHello.EcdheRsaWithAes128GcmSha256], _ => null));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "0xC02B");
    }

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(0, true)]
    [DataRow(3000, false)]
    public async Task ExecuteAsync_Rfc5246Section7_4_6_TheServerAsksForACertificate_SendsItsChainAndAVerifiedSignature(int furtherCertificateLength, bool echoExtendedMasterSecret)
    {
        using DtlsTestServer server = Server(ServerSchemes);
        server.EchoExtendedMasterSecret = echoExtendedMasterSecret;
        DtlsTestServerChannel channel = new(server);
        FakeTls12ClientCertificate certificate = new(furtherCertificateLength);
        var output = new MemoryStream();

        TransferResult result = await ExecuteAsync(channel, output, suites => OwnHandshakeTerms.Allowed(suites, _ => certificate, certificate));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(Hello, output.ToArray());
        Assert.HasCount(certificate.CertificateChain.Count, server.ClientCertificateChain!);
        CollectionAssert.AreEqual(certificate.CertificateChain[0], server.ClientCertificateChain![0]);
        Assert.AreEqual(TlsSignatureScheme.RsaPkcs1Sha256, server.VerifiedClientSignatureScheme, "the first of the server's schemes the key fits");
        Assert.IsLessThanOrEqualTo(1232, channel.Sent.Max(datagram => datagram.Length), "a datagram fits IPv6's smallest packet");
        Assert.IsTrue(certificate.IsDisposed);
    }

    [TestMethod]
    public async Task RunAsync_Rfc6347Section4_2_4_TheFlightWithTheCertificateIsAnsweredLate_IsSentAgainAndCompletes()
    {
        using DtlsTestServer server = Server(ServerSchemes);
        server.DropNextFlight(DtlsServerFlight.Finished);
        DtlsTestServerChannel channel = new(server);
        FakeTls12ClientCertificate certificate = new(3000);

        TrustSettingTlsProvider provider = new(insecure: true) { Terms = suites => OwnHandshakeTerms.Allowed(suites, _ => certificate, certificate) };

        using DtlsClientSession session = await new DtlsClientHandshake(channel, provider, "h", 5684, new StarvedChannelTimeProvider(channel)).RunAsync(CancellationToken.None);

        Assert.IsTrue(server.HandshakeComplete);
        Assert.IsNotNull(server.VerifiedClientSignatureScheme);
    }

    [TestMethod]
    public async Task ExecuteAsync_Rfc5246Section7_4_6_TheServerAsksAndNoCertificateIsGiven_SendsAnEmptyCertificateAndNoSignature()
    {
        using DtlsTestServer server = Server(ServerSchemes);

        TransferResult result = await ExecuteAsync(new DtlsTestServerChannel(server), new MemoryStream(), suites => OwnHandshakeTerms.Allowed(suites, _ => null));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsEmpty(server.ClientCertificateChain!);
        Assert.IsNull(server.VerifiedClientSignatureScheme);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheCertificateFitsNoSchemeOfTheServers_FailsWithExit58InsteadOfLeavingItOut()
    {
        using DtlsTestServer server = Server([TlsSignatureScheme.EcdsaSecp256r1Sha256]);
        FakeTls12ClientCertificate certificate = new();
        var output = new MemoryStream();

        TransferResult result = await ExecuteAsync(new DtlsTestServerChannel(server), output, suites => OwnHandshakeTerms.Allowed(suites, _ => certificate, certificate));

        Assert.AreEqual(CurlExitCode.SslCertProblem, result.ExitCode);
        Assert.AreEqual(0, output.Length);
        Assert.IsNull(server.ClientCertificateChain);
        Assert.IsTrue(certificate.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheServerDoesNotAsk_KeepsTheCertificateBack()
    {
        using DtlsTestServer server = Server();
        FakeTls12ClientCertificate certificate = new();

        TransferResult result = await ExecuteAsync(new DtlsTestServerChannel(server), new MemoryStream(), suites => OwnHandshakeTerms.Allowed(suites, _ => certificate, certificate));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(server.ClientCertificateChain);
    }

    private static DtlsTestServer Server(IReadOnlyList<ushort>? requestedSchemes = null) => new(DtlsTestServerKeyKind.Ecdsa)
    {
        RequestedClientSignatureSchemes = requestedSchemes,
        AnswerApplicationData = datagram =>
        {
            CoapMessage request = CoapMessageEncoding.Decode(datagram);
            return CoapMessageEncoding.Encode(new CoapMessage(CoapMessageType.Acknowledgement, CoapCode.Content, request.MessageId, request.Token, [], Hello));
        },
    };

    private static async Task<TransferResult> ExecuteAsync(DtlsTestServerChannel channel, Stream output, Func<IReadOnlyList<ushort>, OwnHandshakeTerms> terms)
    {
        var handler = new CoapProtocolHandler(
            new ScriptedDatagramConnector(DatagramOpenResult.Opened(channel)),
            length => new byte[length],
            new TrustSettingTlsProvider(insecure: true) { Terms = terms });
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("coaps://h/a"), Output = output, TimeProvider = new SilentTimeProvider() });
    }
}

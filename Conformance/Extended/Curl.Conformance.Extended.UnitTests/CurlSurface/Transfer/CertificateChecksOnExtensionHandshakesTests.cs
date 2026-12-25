using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance.Extended.Coap;
using Curl.Conformance.Extended.Coap.Dtls;
using Curl.Conformance.Extended.DnsQuery.Encrypted;
using Curl.Conformance.Extended.DnsQuery.Reference;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.Coap.Dtls;
using Curl.Conformance.Extended.UnitTests.Coap.Messaging;
using Curl.Conformance.Extended.UnitTests.DnsQuery.Encrypted;
using Curl.Conformance.Extended.UnitTests.Harness;
using Curl.Conformance.Extended.UnitTests.WebTransport.Cases;
using Curl.Conformance.Extended.WebTransport.Server;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer;

/// <summary>
/// Runs the real <c>--mldsa-verify</c>, <c>--require-sct</c> and <c>--dane</c> through the console's own composition over
/// the handshakes the extensions run themselves (BL-7068, ADR-1695): <c>webtransport://</c>, <c>dns://</c> over QUIC and
/// <c>coaps://</c>. The reference servers' certificates hold neither an ML-DSA signature nor an SCT, so the first two
/// refuse them; <c>--dane</c> lets a server named by an IP address stand, so the transfer goes on.
/// </summary>
[TestClass]
public sealed class CertificateChecksOnExtensionHandshakesTests
{
    private const string EmptyLogList = """{"version":"1","operators":[]}""";

    // Nothing is asked of the resolver: a server named by an address has no TLSA name.
    private static readonly string[] PassingCheck = ["--dane", "192.0.2.53"];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task WebTransport_AFailingCheck_ExitsSixtyBeforeTheSessionIsOpened(bool mlDsa) =>
        UnderFailingCheckAsync(mlDsa, async check =>
        {
            using WebTransportReferenceServer server = WebTransportRun.Server(new WebTransportServerScript { EchoBidirectionalStreams = true });

            AssertRefused(await WebTransportRun.RunAsync(server, WebTransportRun.Url, [.. check, "-d", "hi"]));

            Assert.IsNull(server.ConnectFields);
            Assert.IsEmpty(server.BidirectionalStreams);
        });

    [TestMethod]
    public async Task WebTransport_APassingCheck_RunsTheSession()
    {
        using WebTransportReferenceServer server = WebTransportRun.Server(new WebTransportServerScript { EchoBidirectionalStreams = true });

        WebTransportRun.AssertSucceeded(await WebTransportRun.RunAsync(server, "webtransport://127.0.0.1/chat", [.. PassingCheck, "-d", "hi"]), "hi");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task DnsOverQuic_AFailingCheck_ExitsSixtyBeforeTheQueryIsSent(bool mlDsa) =>
        UnderFailingCheckAsync(mlDsa, async check =>
        {
            using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
            using DoqReferenceServer server = DnsOverQuicCases.Server(certificate, Answer);

            AssertRefused(await RunDnsAsync(server, [.. check, "dns://localhost/example.com"]));

            Assert.IsEmpty(server.Received);
        });

    [TestMethod]
    public async Task DnsOverQuic_APassingCheck_WritesTheAnswer()
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        using DoqReferenceServer server = DnsOverQuicCases.Server(certificate, Answer);

        CurlRunResult result = await RunDnsAsync(server, [.. PassingCheck, "dns://127.0.0.1/example.com"]);

        Assert.AreEqual(0, result.ExitCode, WebTransportRun.Text(result.StandardError));
        Assert.HasCount(1, server.Received);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Coaps_AFailingCheck_ExitsSixtyBeforeAnyKeyExchange(bool mlDsa) =>
        UnderFailingCheckAsync(mlDsa, async check =>
        {
            using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
            CoapReferenceServer coap = CoapDtlsRun.CoapServer((request, _) => [CoapResponses.Piggybacked(request, 0x45, "ok"u8.ToArray())]);
            using DtlsReferenceServer server = new(coap, certificate);

            AssertRefused(await CoapDtlsRun.RunAsync(server, ["-k", .. check]));

            Assert.IsFalse(server.ClientFinishedVerified);
            Assert.IsEmpty(coap.Received);
        });

    [TestMethod]
    public async Task Coaps_APassingCheck_WritesTheResponse()
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        using DtlsReferenceServer server = new(CoapDtlsRun.CoapServer((request, _) => [CoapResponses.Piggybacked(request, 0x45, "ok"u8.ToArray())]), certificate);

        CurlRunResult result = await ExtendedConformanceHarness.RunAsync(
            InProcessCurl.RunAsync, [ReferenceRoute.Udp(CoapDtlsRun.Port, server)], ["-sS", "-k", .. PassingCheck, "coaps://127.0.0.1/hello"], timeProvider: new TimerJumpingClock());

        Assert.AreEqual(0, result.ExitCode, WebTransportRun.Text(result.StandardError));
        Assert.AreEqual("ok", WebTransportRun.Text(result.StandardOutput));
    }

    // Runs a case under --mldsa-verify, or under --require-sct with a log list file it writes and deletes.
    private static async Task UnderFailingCheckAsync(bool mlDsa, Func<string[], Task> runCase)
    {
        if (mlDsa)
        {
            await runCase(["--mldsa-verify"]);
            return;
        }

        string logList = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(logList, EmptyLogList);
            await runCase(["--require-sct", logList]);
        }
        finally
        {
            File.Delete(logList);
        }
    }

    private static Task<CurlRunResult> RunDnsAsync(DoqReferenceServer server, params string[] arguments) =>
        UnmovingClockRun.RunAsync(InProcessCurl.RunAsync, [ReferenceRoute.Udp(DoqReferenceServer.Port, server)], ["-sS", "-k", "--dns-transport", "quic", .. arguments]);

    private static IReadOnlyList<DnsReferenceReply> Answer(DnsReferenceQuery query, int index) =>
        [new DnsReferenceReply { Answers = [DnsReferenceRecord.A("example.com.", 300, "192.0.2.1")] }];

    private static void AssertRefused(CurlRunResult result)
    {
        string standardError = Encoding.UTF8.GetString(result.StandardError);
        Assert.AreEqual(60, result.ExitCode, standardError);
        StringAssert.StartsWith(standardError, "curl: (60) ");
        Assert.IsEmpty(result.StandardOutput);
    }
}

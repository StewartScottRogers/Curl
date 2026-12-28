using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-441 (BL-6709): curl 8.23.0's Schannel build writes the text of a TLS setup step that failed before the
/// handshake (a <c>--cert</c> that does not load, a <c>--ciphers</c> list it refuses, a <c>--cacert</c> file it cannot
/// read) as a <c>-v</c> line, after the ALPN offer for the CA file's failure. The lines are what System32 curl printed.
/// </summary>
[TestClass]
public sealed class FitnessStd441Tests
{
    private const string CaFileFailure = "schannel: CA file 'noend.pem' is not correctly formatted";

    [TestMethod]
    [DataRow(CurlExitCode.SslCertProblem, "schannel: Failed to get certificate location or file for nofile.p12")]
    [DataRow(CurlExitCode.SslCipher, "schannel: Failed setting algorithm cipher list")]
    [DataRow(CurlExitCode.SslConnectError, "schannel: TLS 1.3 is not supported with a cipher list; remove the cipher list or allow a lower TLS version")]
    public void FailSetup_InTheSchannelBuild_EchoesTheMessageOnce(CurlExitCode exitCode, string message)
    {
        var events = new RecordingTransferEvents();

        var result = SslStreamTlsProvider.FailSetup(events, ConnectResult.Failed(exitCode, message), ["http/1.1"], isProxy: false, matchesSchannelBuild: true);

        Assert.IsTrue(result.IsErrorMessageEchoed);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { message }, events.Info);
        Assert.IsEmpty(events.TlsEvents);
    }

    [TestMethod]
    public void FailSetup_ACaFileSchannelCannotRead_ReportsTheAlpnOfferBeforeTheMessage()
    {
        var order = new List<string>();
        var events = new RecordingTransferEvents { OnInfo = text => order.Add("info:" + text) };

        var result = SslStreamTlsProvider.FailSetup(events, ConnectResult.Failed(CurlExitCode.SslCacertBadfile, CaFileFailure), ["http/1.1"], isProxy: false, matchesSchannelBuild: true);

        var failed = (TlsHandshakeEvent)events.TlsEvents.Single();
        Assert.IsTrue(failed.Failed);
        CollectionAssert.AreEqual(new[] { "http/1.1" }, failed.OfferedApplicationProtocols.ToArray());
        Assert.IsTrue(result.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { "info:" + CaFileFailure }, order);
    }

    // STD-451 (BL-6710): curl 8.23.0's OpenSSL build echoes the setup failure too, but reports no handshake for it.
    [TestMethod]
    public void FailSetup_InTheOpenSslBuild_EchoesTheFailureWithoutAHandshake()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.SslCacertBadfile, "error adding trust anchors from file: x.pem");

        var result = SslStreamTlsProvider.FailSetup(events, failure, ["http/1.1"], isProxy: false, matchesSchannelBuild: false);

        Assert.IsTrue(result.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { "error adding trust anchors from file: x.pem" }, events.Info);
        Assert.IsEmpty(events.TlsEvents.OfType<TlsHandshakeEvent>().ToArray());
    }

    // STD-451 (BL-6710): curl 8.23.0's OpenSSL build writes a setup step's failf text under -v too.
    [TestMethod]
    public void ReportSetupFailure_EchoesTheTextAsAnInfoLine()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.SslCipher, "failed setting cipher list: BOGUS");

        var reported = TlsFailureEcho.ReportSetupFailure(events, failure);

        Assert.IsTrue(reported.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { "failed setting cipher list: BOGUS" }, events.Info);
    }

    [TestMethod]
    public void ReportTrustBeforeCipherListFailure_InTheSchannelBuild_ReportsTheTrustWithTheCipherWarning()
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTrustBeforeCipherListFailure(events, SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(Ciphers: "NOPE"), "127.0.0.1"), matchesSchannelBuild: true);

        var trust = (TlsTrustEvent)events.TlsEvents.Single();
        Assert.IsTrue(trust.HasCipherList);
        Assert.IsFalse(trust.TargetsIpAddress);
    }

    [TestMethod]
    public void ReportTrustBeforeCipherListFailure_InTheOpenSslBuild_ReportsNothing()
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTrustBeforeCipherListFailure(events, SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(Ciphers: "NOPE"), "localhost"), matchesSchannelBuild: false);

        Assert.IsEmpty(events.TlsEvents);
    }
}

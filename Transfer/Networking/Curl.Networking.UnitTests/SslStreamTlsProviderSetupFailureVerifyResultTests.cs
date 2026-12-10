using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-180 (BL-5830) and STD-345 (BL-6500): a TLS setup that fails before the handshake starts (a
/// <c>--crlfile</c>, <c>--ciphers</c>, <c>--curves</c>, <c>--cert</c> or <c>--key</c> curl cannot use)
/// still reports <c>%{ssl_verify_result}</c> 1 in the OpenSSL build, measured with curl 8.18.0.
/// </summary>
[TestClass]
public sealed class SslStreamTlsProviderSetupFailureVerifyResultTests
{
    [TestMethod]
    [DataRow(CurlExitCode.SslCrlBadfile)]
    [DataRow(CurlExitCode.SslCacertBadfile)]
    [DataRow(CurlExitCode.SslCipher)]
    [DataRow(CurlExitCode.SslCertProblem)]
    [DataRow(CurlExitCode.BadFunctionArgument)]
    public void ReportTlsSetupFailure_InTheOpenSslBuild_ReportsVerifyResultOne(CurlExitCode exitCode)
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTlsSetupFailure(events, exitCode, isProxy: false, matchesSchannelBuild: false);

        Assert.HasCount(1, events.VerifyResults);
        Assert.AreEqual((1L, false), events.VerifyResults[0]);
    }

    [TestMethod]
    public void ReportTlsSetupFailure_ForAnHttpsProxy_ReportsTheProxyVerifyResult()
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTlsSetupFailure(events, CurlExitCode.SslCipher, isProxy: true, matchesSchannelBuild: false);

        Assert.AreEqual((1L, true), events.VerifyResults.Single());
    }

    [TestMethod]
    public void ReportTlsSetupFailure_InTheSchannelBuild_ReportsNothing()
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTlsSetupFailure(events, CurlExitCode.SslCipher, isProxy: false, matchesSchannelBuild: true);

        Assert.IsEmpty(events.VerifyResults);
    }

    [TestMethod]
    public void ReportTlsSetupFailure_WithAnotherExitCode_ReportsNothing()
    {
        var events = new RecordingTransferEvents();

        SslStreamTlsProvider.ReportTlsSetupFailure(events, CurlExitCode.PeerFailedVerification, isProxy: false, matchesSchannelBuild: false);

        Assert.IsEmpty(events.VerifyResults);
    }
}

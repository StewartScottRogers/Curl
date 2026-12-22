using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The QUIC connect reports the origin's certificate verify result as the origin's, never the
/// proxy's, so <c>%{ssl_verify_result}</c> and <c>CURLINFO_SSL_VERIFYRESULT</c> read it (AF-0341).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_OnTheOpenSslBuild_ReportsTheVerifyResultAsTheOrigins()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("Schannel build", false);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), matchesSchannelBuild: false), Target(events));

        await using var connection = result.Connection!;
        var reported = events.VerifyResults.Single();
        Diagnostics.Act("verify result", $"{reported.VerifyResult}, proxy {reported.IsProxy}");
        Diagnostics.Assert("reported as the proxy's", false, reported.IsProxy);
        Assert.IsFalse(reported.IsProxy);
    }

    // curl hands ngtcp2's handshake no cipher list, so @SECLEVEL= in --ciphers does not reach it (measured with curl
    // 8.24.0, BL-6975, ADR-1684); over TCP level 5 refuses any key below 256 bits of security with 66.
    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithASecurityLevelInCiphers_IgnoresIt()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, Ciphers: "DEFAULT@SECLEVEL=5");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target(events));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection!;
        Assert.AreNotEqual(OpenSslVerifyResult.ServerKeyTooWeak, events.VerifyResults.Single().VerifyResult);
    }
}

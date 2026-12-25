using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// <c>--tls-max</c> and <c>--curves</c> on an <c>--http3-only</c> connect (BL-6572, STD-385): QUIC
/// carries TLS 1.3 only, so a ceiling below it is curl 8.23.0's exit 35 "SSL connect error", and
/// <c>--curves</c> narrows the groups the QUIC ClientHello offers as it does on TCP.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(TlsVersion.Tls10, DisplayName = "TLS 1.0")]
    [DataRow(TlsVersion.Tls11, DisplayName = "TLS 1.1")]
    [DataRow(TlsVersion.Tls12, DisplayName = "TLS 1.2")]
    public async Task ConnectMultiplexedAsync_WithATlsCeilingBelowTls13_FailsWithExit35BeforeOpeningAChannel(TlsVersion ceiling)
    {
        // curl 8.23.0 --http3-only --tls-max 1.2: exit 35, "Failed to connect to <host>:<port> after N ms: Could not connect to server" (STD-428).
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, MaximumVersion: ceiling);
        Diagnostics.Arrange("maximum version", ceiling);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target(events));

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("Failed to connect to quic.test:443 after 0 ms: Could not connect to server", result.ErrorMessage);
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithTlsMaxTls13_StillConnects()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls13);
        Diagnostics.Arrange("maximum version", TlsVersion.Tls13);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "OpenSSL build")]
    [DataRow(true, DisplayName = "Windows build")]
    public async Task ConnectMultiplexedAsync_WithCurves_OffersOnlyTheGroupsItNamesAndAKeyShareForTheFirst(bool matchesSchannelBuild)
    {
        // curl 8.23.0 --http3-only --curves secp384r1: the hello offers secp384r1 alone; a server that
        // cannot use it ends the handshake (the in-memory server only knows X25519), exit 7.
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Curves: "secp384r1");
        Diagnostics.Arrange("curves", options.Curves);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), Target(), writesErrorMessage: false);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        CollectionAssert.AreEqual(
            SupportedGroupsExtension.Encode([TlsNamedGroup.Secp384r1]).Data,
            Data(hello, TlsExtensionType.SupportedGroups));
        CollectionAssert.AreEqual(
            new[] { TlsNamedGroup.Secp384r1 },
            KeyShareExtension.DecodeClientShares(Data(hello, TlsExtensionType.KeyShare)).Value!.Select(share => share.Group).ToArray());
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuildWithTwoCurves_SendsAKeyShareForEach()
    {
        // curl 8.24.0 for Windows (LibreSSL), --http3-only --curves P-256:X25519: both groups get a key share (measured, ADR-1923).
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Curves: "P-256:X25519");
        Diagnostics.Arrange("curves", options.Curves);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: true), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        Assert.AreEqual("00040017001d", Convert.ToHexStringLower(Data(hello, TlsExtensionType.SupportedGroups)));
        Assert.AreEqual("0017:65 001d:32", KeyShares(hello));
    }

    [TestMethod]
    [DataRow(false, "no-such-curve", DisplayName = "OpenSSL build, an unknown name")]
    [DataRow(true, "no-such-curve", DisplayName = "Windows build, an unknown name")]
    [DataRow(true, "?no-such-curve", DisplayName = "Windows build, a prefix only OpenSSL reads")]
    public async Task ConnectMultiplexedAsync_WithCurvesTheClientCannotUse_FailsWithExit59BeforeOpeningAChannel(bool matchesSchannelBuild, string curves)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Curves: curves);
        Diagnostics.Arrange("curves", options.Curves);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), Target());

        Diagnostics.Assert("exit code", CurlExitCode.SslCipher, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslCipher, result.ExitCode);
        Assert.AreEqual("Failed to connect to quic.test:443 after 0 ms: Could not use specified SSL cipher", result.ErrorMessage);
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithCurvesThatLeaveNoGroupTls13Uses_FailsWithExit35()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Curves: "?no-such-curve");
        Diagnostics.Arrange("curves", options.Curves);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.IsEmpty(opener.Opened);
    }
}

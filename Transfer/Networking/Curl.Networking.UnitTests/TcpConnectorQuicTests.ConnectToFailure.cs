using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The line that ends a failed QUIC connect, with and without <c>--connect-to</c>, measured with curl 8.24.0 on Windows and Linux (BL-7332).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(null, "quic.test:443", DisplayName = "no --connect-to")]
    [DataRow("::127.0.0.1:", "quic.test:443 via 127.0.0.1:443", DisplayName = "another host")]
    [DataRow("quic.test:443:mapped.test:8443", "quic.test:443 via mapped.test:8443", DisplayName = "another host and port")]
    [DataRow("quic.test:443:[::1]:", "quic.test:443 via ::1:443", DisplayName = "an IPv6 address")]
    [DataRow("other.test:443:mapped.test:8443", "quic.test:443", DisplayName = "a mapping of another host")]
    public async Task ConnectMultiplexedAsync_WhenTheCertificateIsRefused_NamesTheConnectToDestination(string? mapping, string named)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };

        await AssertFailsAsync(opener, mapping, CurlExitCode.PeerFailedVerification, $"Failed to connect to {named} after 0 ms: {NotOk}");
    }

    [TestMethod]
    [DataRow(null, "quic.test:443", DisplayName = "no --connect-to")]
    [DataRow("::mapped.test:8443", "quic.test:443 via mapped.test:8443", DisplayName = "--connect-to")]
    public async Task ConnectMultiplexedAsync_WhenNothingListens_NamesTheConnectToDestination(string? mapping, string named)
    {
        var opener = new QuicServerChannelOpener { ReceiveFailure = new SocketException((int)SocketError.ConnectionRefused) };

        await AssertFailsAsync(opener, mapping, CurlExitCode.CouldntConnect, $"Failed to connect to {named} after 0 ms: Could not connect to server");
    }

    [TestMethod]
    [DataRow(null, "quic.test:443", DisplayName = "no --connect-to")]
    [DataRow("::mapped.test:8443", "quic.test:443 via mapped.test:8443", DisplayName = "--connect-to")]
    public async Task ConnectMultiplexedAsync_WhenTheConnectTimeoutPasses_NamesTheConnectToDestinationInTheLastLine(string? mapping, string named)
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, connectToMappings: MappingsOf(mapping), connectTimeout: TimeSpan.FromSeconds(1));

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        clock.Advance(1000);
        var result = await connecting;

        Diagnostics.Assert("last line", $"Failed to connect to {named} after 1000 ms: Timeout was reached", events.Info[^1]);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual($"Failed to connect to {named} after 1000 ms: Timeout was reached", events.Info[^1]);
    }

    // Measured with --alt-svc and a cache file that sends the origin's h3 elsewhere.
    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenAnAlternativeServiceDoesNotListen_NamesItToo()
    {
        var opener = new QuicServerChannelOpener { ReceiveFailure = new SocketException((int)SocketError.ConnectionRefused) };
        var target = Target() with { AltSvcRoute = new AltSvcRoute("h3", new AltSvcAlternative("h3", "alternative.test", 8443)) };

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), matchesSchannelBuild: false), target);

        const string Expected = "Failed to connect to quic.test:443 via alternative.test:8443 after 0 ms: Could not connect to server";
        Diagnostics.Assert("message", Expected, result.ErrorMessage);
        Assert.AreEqual(Expected, result.ErrorMessage);
    }

    private async Task AssertFailsAsync(QuicServerChannelOpener opener, string? mapping, CurlExitCode exitCode, string message)
    {
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, new ManualTimeProvider(), new TlsClientOptions(), matchesSchannelBuild: false, connectToMappings: MappingsOf(mapping));
        Diagnostics.Arrange("connect-to", mapping);

        var result = await ConnectMultiplexedAsync(connector, Target(events));

        Diagnostics.Assert("message", message, result.ErrorMessage);
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(message, events.Info[^1]);
    }

    private static ConnectToMappings? MappingsOf(string? mapping) => mapping is null ? null : new ConnectToMappings([mapping]);
}

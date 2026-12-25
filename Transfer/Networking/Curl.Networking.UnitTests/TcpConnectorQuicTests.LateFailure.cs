using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>A QUIC attempt that fails once <c>--connect-timeout</c> has passed, measured with curl 8.24.0 (BL-7119, ADR-1761).</summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(SocketError.ConnectionReset, 999, 2, DisplayName = "reset within the limit")]
    [DataRow(SocketError.ConnectionReset, 1000, 1, DisplayName = "reset at the limit")]
    [DataRow(SocketError.ConnectionRefused, 3157, 1, DisplayName = "refused after the limit")]
    public async Task ConnectMultiplexedAsync_WhenAReceiveFails_TimesOutOnlyOnceTheConnectLimitHasPassed(SocketError error, int elapsed, int attempts)
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener { ReceiveFailure = new SocketException((int)error), OpenOutcome = _ => clock.Advance(elapsed) };
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, resolver: new FakeDnsResolver(IPAddress.Loopback, SecondAddress), connectTimeout: TimeSpan.FromSeconds(1));
        Diagnostics.Arrange("failure noticed after", $"{elapsed} ms of a 1000 ms limit");

        var result = await ConnectMultiplexedAsync(connector, Target(events), writesErrorMessage: false);

        // Within the limit the second address is tried, and by its failure the limit has passed too.
        Diagnostics.Act("attempts", opener.Opened.Count);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.HasCount(attempts, opener.Opened);
        var total = elapsed * attempts;
        var address = ((IPEndPoint)opener.Opened[^1].ServerEndPoint).Address;
        Assert.StartsWith("QUIC: ", result.ErrorMessage!);
        CollectionAssert.AreEqual(
            new[]
            {
                result.ErrorMessage,
                $"QUIC connect to {address} port 443 failed: " + (error == SocketError.ConnectionReset ? "Failure when receiving data from the peer" : "Could not connect to server"),
                $"Connection timeout after {total} ms",
                $"Failed to connect to quic.test:443 after {total} ms: Timeout was reached",
            },
            events.Info.TakeLast(4).ToArray());
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheCertificateIsRejectedAfterTheConnectLimit_FailsWithTheTimeoutsText()
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(), OpenOutcome = _ => clock.Advance(2894) };
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, new TlsClientOptions(), connectTimeout: TimeSpan.FromSeconds(1));

        var result = await ConnectMultiplexedAsync(connector, Target(events), writesErrorMessage: false);

        Diagnostics.Assert("exit code", CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timeout after 2894 ms", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[]
            {
                "QUIC connect to 127.0.0.1 port 443 failed: SSL peer certificate or SSH remote key was not OK",
                "Connection timeout after 2894 ms",
                "Failed to connect to quic.test:443 after 2894 ms: Timeout was reached",
            },
            events.Info.TakeLast(3).ToArray());
    }
}

using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <content>
/// The <c>-v</c> lines of the TCP attempt that is second in an <c>--http3</c> race, whose target names when the race
/// started (measured with curl 8.24.0, BL-7300).
/// </content>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow("127.0.0.1")]
    [DataRow("localhost")]
    public async Task ConnectAsync_AsTheSecondAttemptOfARace_CountsFailedToConnectFromTheRaceStartAndWritesNoCacheLines(string host)
    {
        var time = new ManualTimeProvider();
        var dialer = new FakeTcpDialer { DialOutcome = _ => throw new SocketException((int)SocketError.ConnectionRefused) };
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, new FakeTlsProvider(), time);
        var target = new ConnectTarget(host, 47181, UseTls: false);
        await ConnectLoggedAsync(connector, target);
        long raceStarted = time.GetTimestamp();
        time.Advance(101);
        var events = new RecordingTransferEvents();

        ConnectResult result = await ConnectLoggedAsync(connector, target with { Events = events, RaceStarted = raceStarted });

        string failed = $"Failed to connect to {host}:47181 after 101 ms: Could not connect to server";
        Assert.AreEqual(failed, result.ErrorMessage);
        Assert.AreEqual(failed, events.Info[^1]);
        Assert.IsFalse(events.Info.Any(line => line.Contains("DNS cache", StringComparison.Ordinal) || line.EndsWith("was resolved.", StringComparison.Ordinal)));
    }
}

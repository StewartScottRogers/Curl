using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A TCP attempt an <c>--alt-svc</c> entry puts first that has read nothing is named so when h3 starts beside it,
/// as curl 8.24.0 writes it (measured, BL-7297).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(false, "[HTTPS-CONNECT] h2 has not seen any data after 100ms, starting h3", DisplayName = "nothing read")]
    [DataRow(true, "[HTTPS-CONNECT] h2 inconclusive after 200, starting h3", DisplayName = "a byte read")]
    public async Task ConnectMultiplexedAsync_BesideATcpFirstAttempt_SaysWhetherItSawData(bool readsAByte, string expected)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection(new byte[1]) };
        var connector = TracingConnector(opener, "h2", dialer);
        var progress = new TcpConnectProgress();
        var target = Target(events) with { TcpFirstAttemptVersion = "h2", TcpConnectProgress = progress };

        var tcp = await ConnectAsync(connector, target);
        Assert.IsTrue(progress.IsAwaitingFirstData);
        if (readsAByte)
        {
            progress.ReportDataReceived();
        }

        events.Info.Clear();
        var quic = await ConnectMultiplexedAsync(connector, target);

        await using var connection = quic.Connection!;
        CollectionAssert.Contains(FilterLines(events), expected);
    }

    [TestMethod]
    public async Task ConnectAsync_ForATargetAwaitingFirstData_ReportsTheFirstByteReadFromTheDialledConnection()
    {
        var dialer = new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection(new byte[1]) };
        var connector = TracingConnector(new QuicServerChannelOpener(), "h2", dialer);
        var progress = new TcpConnectProgress();

        var tcp = await ConnectAsync(connector, new ConnectTarget("quic.test", 80, UseTls: false) { TcpConnectProgress = progress });
        Assert.IsTrue(progress.IsAwaitingFirstData);
        await tcp.Connection!.ReadAsync(new byte[1], CancellationToken.None);

        Assert.IsFalse(progress.IsAwaitingFirstData);
    }
}

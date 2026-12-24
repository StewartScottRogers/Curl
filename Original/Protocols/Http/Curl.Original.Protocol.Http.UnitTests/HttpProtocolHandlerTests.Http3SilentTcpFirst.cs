using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// curl's soft timeout in a race TCP goes first in: h3 starts half the happy-eyeballs timeout in when the TCP
/// server has sent nothing (measured with curl 8.24.0, BL-7297).
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow(false, 100, DisplayName = "nothing received")]
    [DataRow(true, 200, DisplayName = "a byte received")]
    public async Task ExecuteAsync_Http3TcpFirst_StartsQuicAtHalfTheTimeoutOnlyBesideASilentTcpAttempt(bool receivesData, int startsAt)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        Diagnostics.Arrange("tcp attempt receives data, quic starts at", $"{receivesData}, {startsAt} ms");
        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time, options: TcpFirst)).AsTask();
        await connector.TcpStarted;
        connector.TcpTarget!.TcpConnectProgress!.ReportConnecting();
        if (receivesData)
        {
            connector.TcpTarget.TcpConnectProgress.ReportDataReceived();
        }

        await time.TimerCreatedAsync(TimeSpan.FromMilliseconds(100));
        time.Advance(TimeSpan.FromMilliseconds(99));
        Assert.IsFalse(connector.QuicStarted.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(1));
        if (startsAt == 200)
        {
            Assert.IsFalse(connector.QuicStarted.IsCompleted);
            time.Advance(TimeSpan.FromMilliseconds(100));
        }

        await connector.QuicStarted;
        connector.QuicResult.SetResult(MultiplexedConnectResult.Connected(Http3OkConnection(), null));
        TransferResult result = await transfer;

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(TimeSpan.FromMilliseconds(startsAt), time.GetUtcNow() - DateTimeOffset.UnixEpoch);
    }
}

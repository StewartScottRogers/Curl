using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <content>Only the second attempt of an <c>--http3</c> race is told when the race started (BL-7300).</content>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3TcpAttemptBesideQuic_IsToldWhenTheRaceStarted()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();
        long raceStarted = time.GetTimestamp();

        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.TcpResult.SetResult(ConnectResult.Connected(Connection("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", 65536)));
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "abandoned"));
        await transfer.WaitAsync(TestContext.CancellationToken);

        Assert.IsNull(connector.QuicTarget!.RaceStarted);
        Assert.AreEqual(raceStarted, connector.TcpTarget!.RaceStarted);
    }
}

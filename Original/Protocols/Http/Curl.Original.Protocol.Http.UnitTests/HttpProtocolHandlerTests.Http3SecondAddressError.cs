using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// An <c>--http3</c> race whose TCP attempt was refused, and whose QUIC attempt then tried a name's next address, fails with
/// QUIC's error, not TCP's (measured with curl 8.24.0, BL-7342). TCP's error for an address with no further one is pinned by
/// <see cref="AfterQuicFailed_GivesTheQuicAttemptsExitWithTheMessageOfTheAttemptThatFailedFirst" />.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [Timeout(RaceHangLimitMilliseconds, CooperativeCancellation = true)]
    public async Task ExecuteAsync_Http3QuicTriesAnotherAddressAfterTcpFailed_FailsWithQuicsError()
    {
        const string Refusal = "Failed to connect to localhost:443 after 110 ms: Could not connect to server";
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RacingConnector connector = new();

        // Completed before TCP starts, so the handler sees it fail first whatever the thread pool does.
        connector.TcpResult.SetResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, Refusal));
        Task<TransferResult> transfer = RaceHandler(connector).ExecuteAsync(RaceContext(time)).AsTask();
        await StartTcpAfterTheTimeoutAsync(connector, time);
        connector.TcpTarget!.Events.ReportInfo(Refusal);
        connector.QuicTarget!.Events.ReportInfo("  Trying 127.0.0.1:443...");
        connector.QuicResult.SetResult(MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, TimedOutLine));
        TransferResult result = await transfer.WaitAsync(TestContext.CancellationToken);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(TimedOutLine, result.ErrorMessage);
    }
}

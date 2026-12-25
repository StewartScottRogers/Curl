using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Which attempt's message an <c>--http3</c> transfer fails with when both fail (ADR-1781, ADR-1852). The race is decided over two connects
/// it is already waiting for, so the order they fail in is the test's and not the thread pool's (BL-7314).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DecideTheRaceAsync_BothFail_SaysWhichFailedFirst(bool secondFailsFirst)
    {
        TaskCompletionSource<ConnectResult> first = new();
        TaskCompletionSource<ConnectResult> second = new();
        using CancellationTokenSource firstAbandoned = new();
        using CancellationTokenSource secondAbandoned = new();
        bool? secondWasFirst = null;

        Task<ConnectResult> decided = HttpProtocolHandler.DecideTheRaceAsync(
            first.Task,
            firstAbandoned,
            second.Task,
            secondAbandoned,
            (firstResult, _, secondFailedFirst) =>
            {
                secondWasFirst = secondFailedFirst;
                return firstResult;
            });
        (secondFailsFirst ? second : first).SetResult(ConnectResult.Failed(CurlExitCode.RecvError, "fails first"));
        (secondFailsFirst ? first : second).SetResult(ConnectResult.Failed(CurlExitCode.RecvError, "fails last"));
        await decided;

        Diagnostics.Assert("second failed first", secondFailsFirst, secondWasFirst);
        Assert.AreEqual(secondFailsFirst, secondWasFirst);
    }

    [TestMethod]
    [DataRow(false, true, "tcp", DisplayName = "TCP failed first while both ran")]
    [DataRow(false, false, "quic", DisplayName = "QUIC failed first while both ran")]
    [DataRow(true, false, "tcp", DisplayName = "QUIC failed before TCP started")]
    public void AfterQuicFailed_GivesTheQuicAttemptsExitWithTheMessageOfTheAttemptThatFailedFirst(bool quicEndedAlone, bool tcpFailedFirst, string message)
    {
        ConnectResult result = HttpProtocolHandler.AfterQuicFailed(
            new ConnectTarget("example.com", 443, true),
            ConnectResult.Failed(CurlExitCode.RecvError, "quic"),
            ConnectResult.Refused("tcp", null, connectionNumber: 4),
            quicEndedAlone,
            tcpFailedFirst);

        Diagnostics.Assert("exit code, message, connection", (CurlExitCode.RecvError, message, 4L), (result.ExitCode, result.ErrorMessage, result.ConnectionNumber));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(4L, result.ConnectionNumber);
    }
}

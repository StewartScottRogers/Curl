using Curl.Conformance.Extended.Harness;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.Harness;

[TestClass]
public sealed class UnmovingClockRunTests
{
    [TestMethod]
    public async Task RunAsync_AMaxTimeLongPastOnTheComputersClock_StillEndsWithTheServersAnswer()
    {
        // -m 0.001 has passed on the computer's clock well before the answer comes.
        ScriptedReferenceServer server = new(
            ScriptStep.ReceiveUntil("HELLO\r\n$1\r\n3\r\n"), ScriptStep.Send("%0\r\n"), ScriptStep.ReceiveUntil("PING\r\n"), ScriptStep.Send("+PONG\r\n"));

        CurlRunResult result = await UnmovingClockRun.RunAsync(
            InProcessCurl.RunAsync, [ReferenceRoute.Tcp(6379, server)], ["-sS", "-m", "0.001", "redis://localhost/PING"]);

        Assert.AreEqual(0, result.ExitCode);
        CollectionAssert.AreEqual("PONG\n"u8.ToArray(), result.StandardOutput);
    }

    [TestMethod]
    public async Task EndingAsync_ARunThatNeverEnds_FailsNamingTheTestAndTheCommandLine()
    {
        Task<CurlRunResult> run = new TaskCompletionSource<CurlRunResult>().Task;

        TimeoutException failure = await Assert.ThrowsExactlyAsync<TimeoutException>(
            () => UnmovingClockRun.EndingAsync(run, ["-sS", "redis://localhost/PING"], TimeSpan.Zero));

        Assert.AreEqual(
            "EndingAsync_ARunThatNeverEnds_FailsNamingTheTestAndTheCommandLine: \"curl -sS redis://localhost/PING\" had not ended after 00:00:00.",
            failure.Message);
    }
}

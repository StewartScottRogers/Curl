using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance;

/// <summary>
/// Pins <see cref="UpstreamTest3772Script"/>: upstream's <c>tests/test3772.pl</c> running curl with a standard input
/// that never gives data, passing curl's exit code on, its alarm when curl stays blocked, and its usage message.
/// </summary>
[TestClass]
public sealed class UpstreamTest3772ScriptTests
{
    [TestMethod]
    public async Task RunAsync_CurlEndingItsWait_ReturnsCurlsExitCodeAndGivesCurlTheArguments()
    {
        UpstreamCurlInvocation? given = null;
        UpstreamTest3772Script script = new(TimeProvider.System);

        int exitCode = await script.RunAsync(Invocation("curl", "/dest"), curl =>
        {
            given = curl;
            return Task.FromResult(28);
        });

        Assert.AreEqual(28, exitCode);
        CollectionAssert.AreEqual(new[] { "-q", "-sS", "--max-time", "0.2", "-T", "-", "file:///dest" }, given!.Arguments.ToArray());
    }

    [TestMethod]
    public async Task RunAsync_CurlReadingItsInput_WaitsUntilCurlStopsOnItsOwn()
    {
        UpstreamTest3772Script script = new(TimeProvider.System);

        int exitCode = await script.RunAsync(Invocation("curl", "/dest"), async curl =>
        {
            using CancellationTokenSource timeLimit = new(TimeSpan.FromMilliseconds(50));
            byte[] buffer = new byte[1];
            try
            {
                _ = await curl.StandardInput.ReadAsync(buffer, timeLimit.Token);
            }
            catch (OperationCanceledException)
            {
                return 28;
            }

            return 0;
        });

        Assert.AreEqual(28, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_CurlStillBlockedAfterTheAlarm_ReleasesItsInputAndReturnsOneWithTheMessage()
    {
        UpstreamTest3772Script script = new(new AlarmAtOnceTimeProvider());
        UpstreamCurlInvocation invocation = Invocation("curl", "/dest");
        int reads = 0;

        Task<int> running = script.RunAsync(invocation, async curl =>
        {
            reads = await curl.StandardInput.ReadAsync(new byte[1]);
            return 0;
        });
        int exitCode = await running;

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual(0, reads);
        Assert.AreEqual("curl was still waiting for stdin after 5 seconds\n", Encoding.UTF8.GetString(((MemoryStream)invocation.StandardError).ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_NoDestination_PrintsTheUsageAndReturns255()
    {
        UpstreamTest3772Script script = new(TimeProvider.System);
        UpstreamCurlInvocation invocation = Invocation("curl");

        int exitCode = await script.RunAsync(invocation, _ => throw new AssertFailedException("curl must not run"));

        Assert.AreEqual(255, exitCode);
        Assert.AreEqual("Usage: test3772.pl curl destination\n", Encoding.UTF8.GetString(((MemoryStream)invocation.StandardError).ToArray()));
    }

    [TestMethod]
    public async Task HeldOpenInput_SynchronousRead_WaitsForReleaseThenEndsOfFile()
    {
        UpstreamTest3772Script script = new(TimeProvider.System);
        int bytesRead = -1;

        await script.RunAsync(Invocation("curl", "/dest"), curl =>
        {
            Task<int> read = Task.Run(() => curl.StandardInput.Read(new byte[1], 0, 1));
            Assert.IsFalse(read.Wait(50));
            Assert.IsTrue(curl.StandardInput.CanRead);
            Assert.IsFalse(curl.StandardInput.CanSeek);
            Assert.IsFalse(curl.StandardInput.CanWrite);
            curl.StandardInput.Flush();
            curl.StandardInput.Dispose();
            bytesRead = read.GetAwaiter().GetResult();
            return Task.FromResult(0);
        });

        Assert.AreEqual(0, bytesRead);
    }

    [TestMethod]
    public async Task HeldOpenInput_SeekingOrWriting_IsNotSupported()
    {
        UpstreamTest3772Script script = new(TimeProvider.System);

        await script.RunAsync(Invocation("curl", "/dest"), curl =>
        {
            Stream input = curl.StandardInput;
            Assert.ThrowsExactly<NotSupportedException>(() => input.Length.ToString());
            Assert.ThrowsExactly<NotSupportedException>(() => input.Position.ToString());
            Assert.ThrowsExactly<NotSupportedException>(() => input.Position = 0);
            Assert.ThrowsExactly<NotSupportedException>(() => input.Seek(0, SeekOrigin.Begin));
            Assert.ThrowsExactly<NotSupportedException>(() => input.SetLength(0));
            Assert.ThrowsExactly<NotSupportedException>(() => input.Write(new byte[1], 0, 1));
            return Task.FromResult(0);
        });
    }

    private static UpstreamCurlInvocation Invocation(params string[] arguments) =>
        new(arguments, new MemoryStream(), new MemoryStream(), new MemoryStream(), null!, null!);

    // Every timer fires at once, so the five second alarm has gone off by the time curl is first looked at.
    private sealed class AlarmAtOnceTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }
}

using System.Text;

namespace Curl.Extended.Protocol.McpClient.Stdio;

/// <summary>Checks that a session copies a piped standard error of its server where <c>--stderr</c> points (BL-7351).</summary>
[TestClass]
public sealed class McpStdioSessionStandardErrorTests
{
    [TestMethod]
    public async Task EndAsync_PipedStandardError_HasCopiedEveryByte()
    {
        byte[] written = [.. Enumerable.Range(0, 10_000).Select(index => (byte)index)];
        InMemoryMcpServerProcess process = new(string.Empty) { StandardError = new MemoryStream(written) };
        using MemoryStream destination = new();
        McpStdioSession session = new(process, TimeProvider.System, standardErrorDestination: destination);

        await session.EndAsync();

        CollectionAssert.AreEqual(written, destination.ToArray());
    }

    [TestMethod]
    public async Task EndAsync_NoDestination_LeavesTheStandardErrorUnread()
    {
        using MemoryStream standardError = new("log\n"u8.ToArray());
        InMemoryMcpServerProcess process = new(string.Empty) { StandardError = standardError };
        McpStdioSession session = new(process, TimeProvider.System);

        await session.EndAsync();

        Assert.AreEqual(0, standardError.Position);
    }

    [TestMethod]
    public async Task EndAsync_DestinationCannotBeWritten_EndsTheSessionAsUsual()
    {
        InMemoryMcpServerProcess process = new(string.Empty) { StandardError = new MemoryStream("log\n"u8.ToArray()) };
        MemoryStream closed = new();
        await closed.DisposeAsync();
        McpStdioSession session = new(process, TimeProvider.System, standardErrorDestination: closed);

        await session.EndAsync();

        Assert.IsTrue(process.Disposed);
    }

    // A program the server left running holds the pipe open: the session waits only for the drain limit.
    [TestMethod]
    public async Task EndAsync_StandardErrorNeverEnds_GivesItUpAfterTheDrainLimit()
    {
        InMemoryMcpServerProcess process = new(string.Empty) { StandardError = new NeverEndingStream() };
        ImmediateTimeProvider clock = new();
        using MemoryStream destination = new();
        McpStdioSession session = new(process, clock, standardErrorDestination: destination);

        await session.EndAsync();

        Assert.IsTrue(process.Disposed);
        CollectionAssert.Contains(clock.Delays, McpStdioSession.StandardErrorDrainLimit);
        Assert.AreEqual(0, destination.Length);
    }

    private sealed class NeverEndingStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(new TaskCompletionSource<int>().Task);
    }

    /// <summary>A clock whose timers fire at once, recording how long each was asked to wait.</summary>
    private sealed class ImmediateTimeProvider : TimeProvider
    {
        public List<TimeSpan> Delays { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Delays.Add(dueTime);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}

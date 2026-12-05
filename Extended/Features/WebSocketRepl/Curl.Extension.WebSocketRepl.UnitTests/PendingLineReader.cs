namespace Curl.Extension.WebSocketRepl;

/// <summary>
/// Like <c>Console.In</c> on a terminal typed into once: the first read waits for <see cref="TypeFirstLine" />,
/// later reads never end, and none heeds cancellation.
/// </summary>
internal sealed class PendingLineReader : TextReader
{
    private readonly TaskCompletionSource<string?> firstLine = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource firstReadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int reads;

    /// <summary>Ends once the first read has been asked for.</summary>
    public Task FirstReadStarted => firstReadStarted.Task;

    /// <summary>How many reads have been asked for so far.</summary>
    public int Reads => Volatile.Read(ref reads);

    /// <summary>Gives the first read its line.</summary>
    /// <param name="line">The typed line.</param>
    public void TypeFirstLine(string line) => firstLine.SetResult(line);

    public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref reads) != 1)
        {
            return new(new TaskCompletionSource<string?>().Task);
        }

        firstReadStarted.SetResult();
        return new(firstLine.Task);
    }
}

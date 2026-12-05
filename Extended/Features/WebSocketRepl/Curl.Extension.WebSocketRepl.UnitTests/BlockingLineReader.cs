namespace Curl.Extension.WebSocketRepl;

/// <summary>
/// Like <c>Console.In</c> on a terminal nobody types into: reading a line blocks the calling thread and ignores
/// cancellation. It ends the input when disposed, or after thirty seconds so a caller it blocks fails and does not
/// hang.
/// </summary>
internal sealed class BlockingLineReader : TextReader
{
    private readonly object gate = new();

    private bool isReleased;

    public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (!isReleased)
            {
                Monitor.Wait(gate, TimeSpan.FromSeconds(30));
            }
        }

        return ValueTask.FromResult<string?>(null);
    }

    protected override void Dispose(bool disposing)
    {
        lock (gate)
        {
            isReleased = true;
            Monitor.PulseAll(gate);
        }

        base.Dispose(disposing);
    }
}

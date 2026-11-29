namespace Curl.Extension.WebSocketRepl.Session;

/// <summary>
/// The typed lines shared by one session after another: a line a session stopped awaiting, or could not send,
/// goes to the next session that asks.
/// </summary>
/// <remarks>
/// Each line is awaited on a thread-pool thread, because standard input reads on the calling thread and ignores
/// cancellation. Cancelling abandons the wait and leaves the read pending for the next caller. Callers take turns,
/// so sessions running at the same time never get the same line.
/// </remarks>
/// <param name="input">The typed lines, standard input in the console.</param>
public sealed class WebSocketReplLineReader(TextReader input) : IDisposable
{
    private readonly SemaphoreSlim turn = new(1, 1);

    private Task<string?>? pendingRead;

    /// <summary>Awaits the next line and offers it to <paramref name="useLine" />.</summary>
    /// <param name="useLine">
    /// Given the line, or <see langword="null" /> at the end of input; <see langword="true" /> uses the line up,
    /// <see langword="false" /> keeps it for the next call.
    /// </param>
    /// <param name="cancellationToken">Abandons the wait; the line stays for the next call.</param>
    /// <returns>A task that ends once <paramref name="useLine" /> has.</returns>
    public async Task OfferNextLineAsync(Func<string?, Task<bool>> useLine, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(useLine);
        await turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            pendingRead ??= Task.Run(() => input.ReadLineAsync(CancellationToken.None).AsTask(), CancellationToken.None);
            string? line = await pendingRead.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (await useLine(line).ConfigureAwait(false))
            {
                pendingRead = null;
            }
        }
        finally
        {
            turn.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose() => turn.Dispose();
}

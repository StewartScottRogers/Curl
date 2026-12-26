namespace Curl.Tls;

/// <summary>
/// What a TLS stream's read does with the record it received, sending the server an answer included. A read cancelled
/// meanwhile leaves it running, and the next read waits for it first: half an answer or half a renegotiation would break the
/// connection (BL-7353).
/// </summary>
internal sealed class RecordAnswer
{
    private Task? answer;

    /// <summary>Gets a value indicating whether an answer has begun whose end no read has seen yet.</summary>
    public bool IsUnfinished => answer is not null;

    /// <summary>Takes an answer that has begun and that nothing cancels.</summary>
    /// <param name="begun">The answer.</param>
    public void Begin(Task begun) => answer = begun;

    /// <summary>Waits for the answer to end and gives its failure, once. An answer that has ended is taken even when the wait is cancelled.</summary>
    /// <param name="cancellationToken">Cancels the wait only.</param>
    /// <returns>A task that completes when the answer has ended.</returns>
    public async Task FinishAsync(CancellationToken cancellationToken)
    {
        Task begun = answer!;
        await begun.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!begun.IsCompleted)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        answer = null;
        await begun.ConfigureAwait(false);
    }
}

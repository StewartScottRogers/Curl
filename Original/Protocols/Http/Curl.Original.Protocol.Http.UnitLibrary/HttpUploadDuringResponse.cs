using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Sends a request body and goes on sending it while the response is read, when a response that does not stop
/// the upload arrives while the server holds it up, as curl 8.24.0 reads and sends in one loop (measured, BL-7363; over HTTP/2
/// and HTTP/3, BL-7428).
/// </summary>
/// <param name="turns">The turns the upload and the reading of the response take.</param>
/// <param name="failResponseWait">Ends the wait for the response when the body cannot be read.</param>
/// <param name="upload">The writer of the body.</param>
/// <param name="bodySent">Reports the body sent, or cut short, once its sending has ended beside the response's reading.</param>
internal sealed class HttpUploadDuringResponse(HttpUploadTurns turns, Action<HttpTransferException> failResponseWait, HttpRequestBodyWriter upload, Action bodySent) : IAsyncDisposable
{
    private readonly CancellationTokenSource abandonment = new();

    private Task sending = Task.CompletedTask;

    private bool isGivenUp;

    /// <summary>Gets a value indicating whether the body is, or was, sent while the response was read.</summary>
    internal bool IsBesideTheResponse => turns.AreTaken;

    /// <summary>Gets the turns this takes with the response's reading, for the stream the body goes out on.</summary>
    internal HttpUploadTurns Turns => turns;

    /// <summary>
    /// Sends <paramref name="body" />, and returns once it is sent or cut short, or once the response is to be read meanwhile
    /// (<see cref="IsBesideTheResponse" />).
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="isChunked">Whether it is sent with chunked transfer coding.</param>
    /// <param name="cancellationToken">Cancels the sending.</param>
    /// <returns>A task that completes when the response can be read.</returns>
    /// <exception cref="HttpTransferException">The body could not be read or sent.</exception>
    internal async ValueTask SendAsync(HttpRequestBody body, bool isChunked, CancellationToken cancellationToken)
    {
        sending = SendInTurnAsync(body, isChunked, cancellationToken);
        await Task.WhenAny(sending, turns.HandedOver).ConfigureAwait(false);
        await (IsBesideTheResponse ? turns.TakeAsync() : sending).ConfigureAwait(false);
    }

    /// <summary>Gets a value indicating whether some of the body is still to be sent beside the response, or could not be sent.</summary>
    internal bool IsUnderWay => IsBesideTheResponse && !sending.IsCompletedSuccessfully;

    /// <summary>Gets a value indicating whether the rest of the body is sent before the request is sent again (<see cref="SendRestBeforeResend" />).</summary>
    internal bool SendsRestBeforeResend { get; private set; }

    /// <summary>Lets the body go on to its end although the request is sent again, so the connection can carry the next one.</summary>
    internal void SendRestBeforeResend() => SendsRestBeforeResend = true;

    /// <summary>
    /// Gives up what is still to be sent of the body, because the request is sent again or was refused, and returns once nothing
    /// reads the body any more. Does nothing for a body that was sent whole.
    /// </summary>
    /// <returns>A task that completes once the body can be rewound.</returns>
    internal async ValueTask GiveUpAsync()
    {
        await upload.GiveUpPendingReadAsync().ConfigureAwait(false);
        if (!IsBesideTheResponse || sending.IsCompletedSuccessfully)
        {
            return;
        }

        isGivenUp = true;
        await AbandonAsync().ConfigureAwait(false);
        upload.StopAtResponse();
    }

    /// <summary>
    /// Ends the sending once the response is delivered: gives the rest of the body up when the response closes its connection,
    /// and else waits until it is sent, as curl does. Does nothing for a body not sent beside the response, or given up already.
    /// </summary>
    /// <param name="closesConnection">Whether the response closes its connection.</param>
    /// <returns>Whether the rest of the body was given up, and what the sending failed with, or <see langword="null" />.</returns>
    internal async ValueTask<(bool GivenUp, HttpTransferException? Failure)> FinishAsync(bool closesConnection)
    {
        if (!IsBesideTheResponse || isGivenUp)
        {
            return (false, null);
        }

        if (closesConnection && !sending.IsCompletedSuccessfully)
        {
            await DisposeAsync().ConfigureAwait(false);
            upload.StopAtResponse();
            return (true, null);
        }

        try
        {
            await turns.AwaitOutOfTurnAsync(sending).ConfigureAwait(false);
            return (false, null);
        }
        catch (HttpTransferException failure)
        {
            return (false, failure);
        }
    }

    /// <summary>Gives up a body still being sent beside the response, and waits until nothing more of it is sent.</summary>
    /// <returns>A task that completes once the sending has ended.</returns>
    public async ValueTask DisposeAsync()
    {
        await AbandonAsync().ConfigureAwait(false);
        abandonment.Dispose();
    }

    /// <summary>Cancels the sending and waits until it has ended, with the turn the caller's again.</summary>
    private async ValueTask AbandonAsync()
    {
        if (!sending.IsCompleted)
        {
            await abandonment.CancelAsync().ConfigureAwait(false);
            turns.GiveUp();
            await sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await turns.TakeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends the body and, beside the response, reports it, unless it was given up, and gives up the turn however the sending ends.
    /// A body that could not be read ends the response's reading too; a failed send does not, since the response is delivered first.
    /// </summary>
    private async Task SendInTurnAsync(HttpRequestBody body, bool isChunked, CancellationToken cancellationToken)
    {
        using CancellationTokenSource sendingEnds = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, abandonment.Token);
        try
        {
            await upload.WriteAsync(body, isChunked, sendingEnds.Token).ConfigureAwait(false);
            if (IsBesideTheResponse)
            {
                sendingEnds.Token.ThrowIfCancellationRequested();
                bodySent();
            }
        }
        catch (HttpTransferException failure) when (failure.ExitCode != CurlExitCode.SendError)
        {
            failResponseWait(failure);
            throw;
        }
        finally
        {
            if (IsBesideTheResponse)
            {
                turns.GiveUp();
            }
        }
    }
}

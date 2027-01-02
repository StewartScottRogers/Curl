using System.Globalization;
using Curl.Extended.Protocol.Coap.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Secure;

/// <summary>
/// Holds a <c>coaps://</c> transfer's name lookup and DTLS handshake to <c>--connect-timeout</c>, 300 seconds when it is not
/// given, counted from the start of the lookup (ADR-2055). <c>coap://</c> has no handshake, and its exchange ends by
/// itself after its last retransmission, so it is not limited.
/// </summary>
internal sealed class CoapConnectLimit : IDisposable
{
    /// <summary>curl's default connect timeout.</summary>
    public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(300);

    private readonly TimeProvider timeProvider;

    private readonly long started;

    private readonly CancellationToken transferCancellation;

    private readonly CancellationTokenSource deadline;

    private readonly CancellationTokenSource linked;

    /// <summary>Starts the limit.</summary>
    /// <param name="context">The transfer, whose URL, <c>--connect-timeout</c>, clock and token it takes.</param>
    public CoapConnectLimit(ITransferContext context)
    {
        timeProvider = context.TimeProvider;
        started = timeProvider.GetTimestamp();
        transferCancellation = context.CancellationToken;
        TimeSpan limit = context.ConnectTimeout is { } given && given > TimeSpan.Zero ? given : DefaultConnectTimeout;
        deadline = CoapRequest.IsSecure(context.Url) ? new CancellationTokenSource(limit, timeProvider) : new CancellationTokenSource();
        linked = CancellationTokenSource.CreateLinkedTokenSource(transferCancellation, deadline.Token);
    }

    /// <summary>Runs one step of connecting under the limit.</summary>
    /// <typeparam name="T">What the step gives.</typeparam>
    /// <param name="step">The step, given the token that stops it.</param>
    /// <returns>What the step gave.</returns>
    /// <exception cref="CoapException">The limit passed, exit 28.</exception>
    /// <exception cref="OperationCanceledException">The transfer was cancelled, by <c>-m</c> for one.</exception>
    public async ValueTask<T> RunAsync<T>(Func<CancellationToken, ValueTask<T>> step)
    {
        try
        {
            return await step(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !transferCancellation.IsCancellationRequested)
        {
            long milliseconds = (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;
            throw new CoapException(CurlExitCode.OperationTimedOut, string.Create(CultureInfo.InvariantCulture, $"Connection timed out after {milliseconds} milliseconds"));
        }
    }

    /// <summary>Ends the limit once the handshake is over, so that nothing the connecting started is cancelled during the exchange.</summary>
    public void Stop() => deadline.CancelAfter(Timeout.InfiniteTimeSpan);

    /// <summary>Releases the timer.</summary>
    public void Dispose()
    {
        linked.Dispose();
        deadline.Dispose();
    }
}

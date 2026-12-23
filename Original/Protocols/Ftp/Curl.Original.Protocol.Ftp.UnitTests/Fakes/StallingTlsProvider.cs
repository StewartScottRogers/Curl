using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// An <see cref="ITlsProvider" /> that answers the first handshakes with <paramref name="results" />, in order, and
/// stalls every later one until it is cancelled, as a server that never completes a handshake does.
/// </summary>
/// <param name="results">The result of each handshake that completes.</param>
public sealed class StallingTlsProvider(params ConnectResult[] results) : ITlsProvider
{
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int handshakes;

    /// <summary>Gets a task completed once a stalled handshake has started.</summary>
    public Task Started => started.Task;

    /// <summary>Gets or sets the connection <see cref="ConnectionWasClosedWhenCancelled" /> watches.</summary>
    public ScriptedConnection? DataConnection { get; init; }

    /// <summary>Gets whether <see cref="DataConnection" /> was already closed when the stalled handshake was cancelled.</summary>
    public bool ConnectionWasClosedWhenCancelled { get; private set; }

    /// <inheritdoc />
    public async ValueTask<ConnectResult> AuthenticateAsClientAsync(
        IConnection plaintext, string targetHost, CancellationToken cancellationToken)
    {
        if (handshakes < results.Length)
        {
            return results[handshakes++];
        }

        await using CancellationTokenRegistration watching =
            cancellationToken.Register(() => ConnectionWasClosedWhenCancelled = DataConnection?.IsDisposed == true);
        started.TrySetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("An infinite delay ended without being cancelled.");
    }
}

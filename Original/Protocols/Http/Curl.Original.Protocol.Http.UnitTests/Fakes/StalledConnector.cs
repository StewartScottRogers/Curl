using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>
/// An <see cref="IConnector" /> whose connect never completes: it waits until its token is
/// cancelled, as a connect to an address that never answers does.
/// </summary>
public sealed class StalledConnector : IConnector
{
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Gets a task that completes when a connect has started to wait.
    /// </summary>
    public Task Started => started.Task;

    /// <summary>
    /// Gets a value indicating whether the stall is a TLS handshake over an open TCP connection: the
    /// cancellation then carries the open-connection result, as the real connector's does.
    /// </summary>
    public bool StallsInHandshake { get; init; }

    /// <inheritdoc />
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        started.TrySetResult();
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException canceled) when (StallsInHandshake)
        {
            canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] = ConnectResult.Failed(CurlExitCode.OperationTimedOut, canceled.Message).WithTcpConnectedBeforeFailure(true);
            throw;
        }

        throw new InvalidOperationException("An infinite wait ended without cancellation.");
    }

    /// <inheritdoc />
    public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        started.TrySetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("An infinite wait ended without cancellation.");
    }
}

using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Transport.Tcp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Transport.Tls;

/// <summary>
/// The octet-counting channel over TLS, which also listens for the collector's refusal. Under TLS 1.3 a collector judges
/// the client's certificate after the client's handshake has ended, so its alert arrives after messages have been
/// written. After the last message the channel ends its sending side and reads until the collector closes or the wait
/// (<see cref="AnswerWait" />) passes: an alert or a reset fails the transfer with exit 56; a close, with or without
/// <c>close_notify</c>, and a collector that stays silent do not. A failed send gives the alert, when one is waiting,
/// in place of exit 55 (ADR-2006).
/// </summary>
/// <param name="connection">The open TLS connection, which disposing the channel closes.</param>
/// <param name="timeProvider">Times the wait.</param>
/// <param name="maxTime"><c>-m</c>'s value, or <see langword="null" />; the wait is at most half of it.</param>
internal sealed class SyslogTlsChannel(IConnection connection, TimeProvider timeProvider, TimeSpan? maxTime) : ISyslogChannel
{
    /// <summary>The longest the channel waits for the collector's alert or close after ending its sending side.</summary>
    public static TimeSpan AnswerWait { get; } = TimeSpan.FromSeconds(1);

    private readonly SyslogOctetCountingChannel frames = new(connection);

    /// <inheritdoc />
    public async ValueTask<byte[]> SendAsync(byte[] message, CancellationToken cancellationToken)
    {
        Task<byte[]> send = frames.SendAsync(message, cancellationToken).AsTask();
        if (await FailureOfAsync(new ValueTask(send)).ConfigureAwait(false) is { } failure)
        {
            await ThrowAnyRefusalAsync(cancellationToken).ConfigureAwait(false);
            throw failure;
        }

        return await send.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask CompleteAsync(CancellationToken cancellationToken)
    {
        SyslogException? failure = await FailureOfAsync(frames.CompleteAsync(cancellationToken)).ConfigureAwait(false);
        await ThrowAnyRefusalAsync(cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            throw failure;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => frames.DisposeAsync();

    private static async ValueTask<SyslogException?> FailureOfAsync(ValueTask step)
    {
        try
        {
            await step.ConfigureAwait(false);
            return null;
        }
        catch (SyslogException failure)
        {
            return failure;
        }
    }

    private TimeSpan Wait() => maxTime is { } most && most > TimeSpan.Zero && most / 2 < AnswerWait ? most / 2 : AnswerWait;

    // Reads, and drops, what the collector sends until it closes or the wait passes.
    private async ValueTask ThrowAnyRefusalAsync(CancellationToken cancellationToken)
    {
        using CancellationTokenSource wait = new(Wait(), timeProvider);
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(wait.Token, cancellationToken);
        byte[] dropped = new byte[512];
        try
        {
            while (await connection.ReadAsync(dropped, either.Token).ConfigureAwait(false) > 0)
            {
                // A read with bytes at hand may not look at the token, and a collector that keeps sending must not hold the wait.
                either.Token.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The collector kept the connection open and said nothing: no refusal.
        }
        catch (MissingCloseNotifyException end) when (end.IsEndWithoutCloseNotify)
        {
            // The collector closed without close_notify: no refusal.
        }
        catch (MissingCloseNotifyException refusal)
        {
            throw new SyslogException(refusal.ExitCode, refusal.Message);
        }
        catch (IOException failure)
        {
            throw new SyslogException(CurlExitCode.RecvError, CurlSocketErrorText.ReceiveFailure(failure) ?? "Failure when receiving data from the peer");
        }
    }
}

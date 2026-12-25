namespace Curl.Protocol.Abstractions;

/// <summary>
/// A datagram channel that can move itself off a network path that stopped delivering without any send or receive
/// failing. Its user asks it to check the path once nothing has arrived for <see cref="QuietBeforePathCheck" />, and
/// sends something afterwards, so the peer learns the address the channel now sends from (ADR-1886).
/// </summary>
public interface IPathCheckingDatagramChannel : IDatagramChannel
{
    /// <summary>Gets how long nothing may arrive before the path is checked.</summary>
    TimeSpan QuietBeforePathCheck { get; }

    /// <summary>
    /// Moves the channel to the local address the system now reaches the server from, when that has changed; otherwise
    /// does nothing. No receive is pending on the channel while this runs.
    /// </summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>A task that completes when the channel is ready to send and receive again.</returns>
    ValueTask CheckPathAsync(CancellationToken cancellationToken);
}

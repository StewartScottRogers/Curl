using System.Net;
using Curl.Protocol.Abstractions;
using Curl.Ssh.Connection;

namespace Curl.Extension.SshJump;

/// <summary>
/// A transfer's connection through the jump host: the bytes of its <c>direct-tcpip</c> channel, and on
/// disposal the channel closed (RFC 4254 section 5.3) and then the connection to the jump host.
/// </summary>
/// <param name="channel">The open channel to the transfer's host and port.</param>
/// <param name="jumpConnection">The connection to the jump host the channel runs over, which this connection owns.</param>
/// <param name="timeProvider">The clock the wait for the jump host's close runs on.</param>
internal sealed class SshJumpConnection(SshDirectTcpipChannel channel, IConnection jumpConnection, TimeProvider timeProvider) : IConnection
{
    /// <summary>How long a close waits for the jump host's <c>CHANNEL_CLOSE</c> when the target has answered all that was written (ADR-2031).</summary>
    internal static readonly TimeSpan CloseReplyLimit = TimeSpan.FromSeconds(1);

    /// <summary>How long that wait is when bytes were written that nothing has been read after, which the jump host may still be passing on (ADR-2031).</summary>
    internal static readonly TimeSpan UnansweredDataCloseReplyLimit = TimeSpan.FromSeconds(10);

    private bool hasUnansweredData;

    /// <inheritdoc />
    public bool IsSecure => channel.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => channel.RemoteEndPoint;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        int read = await channel.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        hasUnansweredData &= read == 0;
        return read;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        hasUnansweredData |= !buffer.IsEmpty;
        return channel.WriteAsync(buffer, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) =>
        channel.FlushAsync(cancellationToken);

    /// <summary>
    /// Closes the channel, then the connection to the jump host; a jump host that has already gone away
    /// does not fail the close, and one that has gone silent is waited for no longer than <see cref="CloseReplyLimit" />
    /// or <see cref="UnansweredDataCloseReplyLimit" />, as curl does not wait for the other side's close.
    /// </summary>
    /// <returns>A task that completes once both are closed.</returns>
    public async ValueTask DisposeAsync()
    {
        // A close the jump host cannot answer, as it has gone away, still closes its connection.
        // Disposing the jump connection ends a read this gave up on.
        TimeSpan limit = hasUnansweredData ? UnansweredDataCloseReplyLimit : CloseReplyLimit;
        await channel.DisposeAsync().AsTask().WaitAsync(limit, timeProvider).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await jumpConnection.DisposeAsync().ConfigureAwait(false);
    }
}

using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// An <see cref="IPendingConnection" /> bound to <paramref name="localEndPoint" /> whose accept
/// returns <paramref name="accepted" />, or, when that is <see langword="null" />, waits until
/// its token is cancelled, as a server that never connects back leaves it.
/// </summary>
/// <param name="localEndPoint">The address and port it reports being bound to.</param>
/// <param name="accepted">What the accept returns; <see langword="null" /> for a peer that never connects.</param>
public sealed class ScriptedPendingConnection(IPEndPoint localEndPoint, ConnectResult? accepted) : IPendingConnection
{
    /// <inheritdoc />
    public EndPoint LocalEndPoint => localEndPoint;

    /// <summary>Gets whether the server has connected already, so curl accepts right after <c>EPRT</c> or <c>PORT</c>.</summary>
    public bool HasConnectionWaiting { get; init; }

    /// <summary>
    /// Gets whether the server connects only after it has answered the transfer command: the first accept, which the
    /// handler makes while it awaits that reply, finishes only once it is cancelled.
    /// </summary>
    public bool ConnectsAfterTheReply { get; init; }

    /// <summary>Gets a value indicating whether the listening was stopped.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets a value indicating whether the accept was awaited.</summary>
    public bool WasAccepted { get; private set; }

    /// <inheritdoc />
    public async ValueTask<ConnectResult> AcceptAsync(CancellationToken cancellationToken)
    {
        bool isFirst = !WasAccepted;
        WasAccepted = true;
        if (ConnectsAfterTheReply && isFirst)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return accepted!;
        }

        if (accepted is null)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        return accepted!;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}

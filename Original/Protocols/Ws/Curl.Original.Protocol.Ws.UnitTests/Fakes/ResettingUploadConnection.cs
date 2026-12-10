using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws.Fakes;

/// <summary>
/// A WebSocket server that takes the upgrade request and <paramref name="framesBeforeFailing" /> upload frames, then ends
/// the connection under the upload (BL-6680): the next write throws an <see cref="IOException" />, and the read the client
/// has pending either fails with one too (<paramref name="resets" />, as a TCP reset fails both directions) or gives zero
/// (a plain close).
/// </summary>
/// <param name="head">The reply head the first read gives.</param>
/// <param name="framesBeforeFailing">How many upload writes succeed after the request.</param>
/// <param name="resets">Whether the pending read fails rather than ending.</param>
internal sealed class ResettingUploadConnection(byte[] head, int framesBeforeFailing, bool resets) : IConnection
{
    private readonly TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private bool headGiven;

    private int writes;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (!headGiven)
        {
            headGiven = true;
            head.CopyTo(buffer);
            return head.Length;
        }

        await ended.Task.ConfigureAwait(false);
        return 0;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (++writes > framesBeforeFailing + 1)
        {
            if (resets)
            {
                ended.SetException(new IOException("Connection was reset"));
            }
            else
            {
                ended.SetResult();
            }

            throw new IOException("Connection was reset");
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

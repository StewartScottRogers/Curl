using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws.Fakes;

/// <summary>
/// A WebSocket server that echoes what it has read of an upload and then resets the connection under it (BL-6712, STD-462):
/// the reply head and the <paramref name="echo" /> bytes are there to read at once, the next write after
/// <paramref name="framesBeforeFailing" /> upload writes throws an <see cref="IOException" />, and the read after the echo
/// fails with one too.
/// </summary>
/// <param name="head">The reply head the first read gives.</param>
/// <param name="echo">The frame bytes the second read gives.</param>
/// <param name="framesBeforeFailing">How many upload writes succeed after the request.</param>
internal sealed class EchoThenResetUploadConnection(byte[] head, byte[] echo, int framesBeforeFailing) : IConnection
{
    private readonly TaskCompletionSource reset = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int reads;

    private int writes;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        byte[]? bytes = ++reads switch
        {
            1 => head,
            2 => echo,
            _ => null,
        };
        if (bytes is null)
        {
            await reset.Task.ConfigureAwait(false);
            return 0;
        }

        bytes.CopyTo(buffer);
        return bytes.Length;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (++writes > framesBeforeFailing + 1)
        {
            reset.SetException(new IOException("Connection was reset"));
            throw new IOException("Connection was reset");
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

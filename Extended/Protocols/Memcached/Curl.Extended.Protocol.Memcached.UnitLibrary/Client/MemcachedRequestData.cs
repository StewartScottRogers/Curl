using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>The bytes a storage command stores: <c>-d</c>'s, or the whole of <c>-T</c>'s file or pipe.</summary>
internal static class MemcachedRequestData
{
    /// <summary>The most bytes of a <c>-T</c> upload held in memory, as the specification says: 64 MiB.</summary>
    internal const int MaximumUploadLength = 64 * 1024 * 1024;

    /// <summary>Whether the transfer was given data: <c>-d</c>, even an empty one, or <c>-T</c>.</summary>
    internal static bool IsGiven(ITransferContext context) => context.PostData is not null || context.Upload is not null;

    /// <summary>
    /// Gives the data, reading an upload to its end, or <see langword="null" /> when the upload is longer than
    /// <see cref="MaximumUploadLength" />. Gives no bytes when no data was given.
    /// </summary>
    internal static async ValueTask<ReadOnlyMemory<byte>?> ReadAsync(ITransferContext context)
    {
        if (context.PostData is not null || context.Upload is not { } upload)
        {
            return context.PostData ?? ReadOnlyMemory<byte>.Empty;
        }

        using MemoryStream data = new();
        byte[] chunk = new byte[81920];
        int read;
        while ((read = await upload.ReadAsync(chunk, context.CancellationToken).ConfigureAwait(false)) > 0)
        {
            if (data.Length + read > MaximumUploadLength)
            {
                return null;
            }

            data.Write(chunk, 0, read);
        }

        return data.ToArray();
    }
}

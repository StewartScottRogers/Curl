using System.Text;
using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.Memcached;

/// <summary>Reads command lines and data blocks, as memcached's protocol.txt frames them, from one connection.</summary>
/// <param name="connection">The server's end of the connection.</param>
internal sealed class MemcachedReferenceRequestReader(ReferenceConnection connection)
{
    private readonly byte[] buffer = new byte[4096];

    private int start;

    private int end;

    /// <summary>Gets a value indicating whether another whole line arrived with what has been read.</summary>
    internal bool HoldsAnotherLine => Array.IndexOf(buffer, (byte)'\n', start, end - start) >= 0;

    /// <summary>Reads the next line without its <c>\n</c> or <c>\r\n</c>, or <see langword="null" /> once the client closed.</summary>
    internal async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        List<byte> line = [];
        while (await FillAsync(cancellationToken).ConfigureAwait(false))
        {
            byte next = buffer[start++];
            if (next == (byte)'\n')
            {
                return Encoding.Latin1.GetString([.. line]).TrimEnd('\r');
            }

            line.Add(next);
        }

        return null;
    }

    /// <summary>
    /// Reads a data block of <paramref name="length" /> bytes and the two after it.
    /// </summary>
    /// <returns>
    /// Whether the client sent them all before it closed, and the block, or <see langword="null" /> when <c>\r\n</c> did not
    /// follow it.
    /// </returns>
    internal async ValueTask<(bool Whole, byte[]? Data)> ReadDataAsync(int length, CancellationToken cancellationToken)
    {
        byte[] block = new byte[length + 2];
        for (int index = 0; index < block.Length; index++)
        {
            if (!await FillAsync(cancellationToken).ConfigureAwait(false))
            {
                return (false, null);
            }

            block[index] = buffer[start++];
        }

        return (true, block.AsSpan(length).SequenceEqual("\r\n"u8) ? block[..length] : null);
    }

    private async ValueTask<bool> FillAsync(CancellationToken cancellationToken)
    {
        if (start < end)
        {
            return true;
        }

        start = 0;
        end = await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        return end > 0;
    }
}

using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>
/// Reads lines and data blocks off one connection, however the bytes arrive. A line ends with CR LF and holds at most
/// <see cref="MaximumLineLength"/> bytes, and memory for a data block is taken only as its bytes arrive (ADR-1999).
/// Keeps what it has read beyond a reply, so one reader serves every command of a connection.
/// </summary>
internal sealed class MemcachedReplyReader(IConnection transport, CancellationToken cancellationToken)
{
    /// <summary>The longest reply line read, CR LF not counted.</summary>
    internal const int MaximumLineLength = 8192;

    private readonly byte[] buffer = new byte[16384];

    private int start;

    private int end;

    /// <summary>Whether every byte read off the connection has been taken, so it stands between two replies.</summary>
    internal bool IsDrained => start == end;

    /// <summary>Gives the next line without its CR LF, as UTF-8 text.</summary>
    internal async ValueTask<string> ReadLineAsync()
    {
        using MemoryStream line = new();
        while (true)
        {
            await FillWhenEmptyAsync().ConfigureAwait(false);
            int newline = Array.IndexOf(buffer, (byte)'\n', start, end - start);
            int upTo = newline < 0 ? end : newline + 1;
            line.Write(buffer, start, upTo - start);
            start = upTo;
            if (line.Length > MaximumLineLength + 2)
            {
                throw Unreadable("a line is too long");
            }

            if (newline >= 0)
            {
                return TextWithoutLineEnd(line.ToArray());
            }
        }
    }

    /// <summary>Gives the next <paramref name="length"/> bytes and reads the CR LF that must follow them.</summary>
    internal async ValueTask<byte[]> ReadBlockAsync(int length)
    {
        using MemoryStream block = new();
        while (block.Length < length)
        {
            await FillWhenEmptyAsync().ConfigureAwait(false);
            int count = (int)Math.Min(length - block.Length, end - start);
            block.Write(buffer, start, count);
            start += count;
        }

        return (await ReadLineAsync().ConfigureAwait(false)).Length == 0
            ? block.ToArray()
            : throw Unreadable("a value is longer than its length");
    }

    /// <summary>Gives the failure of a reply that cannot be read: exit 8.</summary>
    internal static MemcachedReplyException Unreadable(string detail) =>
        new(CurlExitCode.WeirdServerReply, $"Unreadable memcached reply: {detail}");

    private static string TextWithoutLineEnd(byte[] line) =>
        line.Length >= 2 && line[^2] == (byte)'\r'
            ? Encoding.UTF8.GetString(line, 0, line.Length - 2)
            : throw Unreadable("a line does not end with CR LF");

    private async ValueTask FillWhenEmptyAsync()
    {
        if (start < end)
        {
            return;
        }

        start = 0;
        end = await transport.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (end == 0)
        {
            throw new MemcachedReplyException(CurlExitCode.RecvError, "The memcached server closed the connection before the whole reply");
        }
    }
}

using System.Globalization;
using System.Text;

namespace Curl.Extension.OpenTelemetry.Otlp;

/// <summary>
/// Reads and drops what a collector sends after its status line, so that the connection is not closed while the collector
/// is still writing (BL-6740): the header fields, then the body by the chunked coding, <c>Content-Length</c> or the close
/// (RFC 9112 §6.3, §7.1). It stops at <see cref="MaxLength" /> bytes, and at anything it cannot frame.
/// </summary>
/// <param name="connection">The connection to the collector, read as far as the end of the status line.</param>
internal sealed class OtlpCollectorAnswerRemainder(IConnection connection)
{
    /// <summary>The most bytes read after the status line; an OTLP answer is far smaller.</summary>
    internal const int MaxLength = 1048576;

    private const long UntilClose = long.MaxValue;

    private readonly byte[] _buffer = new byte[4096];

    // Zero once the limit is reached or the collector has closed, after which every read gives nothing.
    private int _bytesLeft = MaxLength;

    /// <summary>Reads to the end of the answer.</summary>
    /// <param name="status">The answer's status code, which decides whether it can have a body.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>A task that completes at the end of the answer, at the limit or when the collector closes.</returns>
    internal async Task ReadAsync(int status, CancellationToken cancellationToken)
    {
        var (isChunked, length) = await ReadHeaderFieldsAsync(cancellationToken);
        if (status is < 200 or 204 or 304)
        {
            return;
        }

        if (isChunked)
        {
            await ReadChunksAsync(cancellationToken);
        }
        else
        {
            await DropAsync(length, cancellationToken);
        }
    }

    private async Task<(bool IsChunked, long Length)> ReadHeaderFieldsAsync(CancellationToken cancellationToken)
    {
        var isChunked = false;
        var length = UntilClose;
        while (await ReadLineAsync(cancellationToken) is { Length: > 0 } line)
        {
            var field = line.Split(':', 2, StringSplitOptions.TrimEntries);
            if (field[0].Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
            {
                isChunked = field[^1].EndsWith("chunked", StringComparison.OrdinalIgnoreCase);
            }
            else if (field[0].Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(field[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var given))
            {
                length = given;
            }
        }

        return (isChunked, length);
    }

    private async Task ReadChunksAsync(CancellationToken cancellationToken)
    {
        var size = await ReadChunkSizeAsync(cancellationToken);
        while (size > 0)
        {
            await DropAsync(size, cancellationToken);
            await ReadLineAsync(cancellationToken);
            size = await ReadChunkSizeAsync(cancellationToken);
        }

        // The trailer fields end at an empty line. A line that is no chunk size (-1) leaves nothing that can be framed.
        while (size == 0 && await ReadLineAsync(cancellationToken) is { Length: > 0 })
        {
        }
    }

    private async Task<long> ReadChunkSizeAsync(CancellationToken cancellationToken)
    {
        var line = await ReadLineAsync(cancellationToken) ?? string.Empty;
        return long.TryParse(line.Split(';')[0].Trim(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size) ? size : -1;
    }

    private async Task DropAsync(long count, CancellationToken cancellationToken)
    {
        var read = -1;
        while (count > 0 && read != 0)
        {
            read = await ReadSomeAsync((int)Math.Min(count, _buffer.Length), cancellationToken);
            count -= read;
        }
    }

    // Gives null when the limit or the close comes before the end of the line.
    private async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        var line = new StringBuilder();
        while (await ReadSomeAsync(1, cancellationToken) == 1)
        {
            if (_buffer[0] == '\n')
            {
                return line.ToString().TrimEnd('\r');
            }

            line.Append((char)_buffer[0]);
        }

        return null;
    }

    private async Task<int> ReadSomeAsync(int count, CancellationToken cancellationToken)
    {
        if (_bytesLeft == 0)
        {
            return 0;
        }

        var read = await connection.ReadAsync(_buffer.AsMemory(0, Math.Min(count, _bytesLeft)), cancellationToken);
        _bytesLeft = read == 0 ? 0 : _bytesLeft - read;
        return read;
    }
}

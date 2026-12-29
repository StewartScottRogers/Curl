using System.Globalization;
using System.Text;

namespace Curl.Engine;

/// <summary>
/// Follows the framing of one chunked response body, read by read, and writes the <c>[WRITE]</c> lines curl
/// 8.24.0's chunked decoder writes for it under <c>--trace-config write</c> (measured, BL-7540 Notes). It
/// only reads the bytes to word the lines; the transfer's own decoder is what takes the chunks apart.
/// </summary>
/// <param name="writesRawBody">Whether <c>--raw</c> is on: the whole read is then written as the body before the decoder's lines.</param>
internal sealed class ChunkedBodyWriteTrace(bool writesRawBody)
{
    private readonly List<byte> _line = [];
    private long _remaining;
    private Part _part = Part.SizeLine;

    private enum Part
    {
        SizeLine,
        Data,
        DataEnd,
        Trailer,
        Done,
    }

    /// <summary>Gives the lines for one read of the body, in the order curl writes them.</summary>
    /// <param name="bytes">The bytes read, framing included.</param>
    /// <returns>The lines.</returns>
    public IReadOnlyList<string> LinesFor(ReadOnlySpan<byte> bytes)
    {
        List<string> lines = [];
        if (writesRawBody)
        {
            WriteBody(lines, bytes.Length);
        }

        while (!bytes.IsEmpty && _part != Part.Done)
        {
            bytes = _part == Part.Data ? TakeData(lines, bytes) : TakeLineBytes(lines, bytes);
        }

        return lines;
    }

    /// <summary>Adds the two lines curl writes for a block of body bytes it hands to the output.</summary>
    /// <param name="lines">The lines so far.</param>
    /// <param name="length">The block's length.</param>
    internal static void WriteBody(List<string> lines, int length)
    {
        lines.Add(Invariant($"[WRITE] [OUT] wrote {length} body bytes, type=1 -> {length}"));
        lines.Add(Invariant($"[WRITE] download_write body(type=1, blen={length}) -> 0"));
    }

    private ReadOnlySpan<byte> TakeData(List<string> lines, ReadOnlySpan<byte> bytes)
    {
        int taken = (int)Math.Min(_remaining, bytes.Length);
        _remaining -= taken;
        if (!writesRawBody)
        {
            WriteBody(lines, taken);
        }

        lines.Add(Invariant($"[WRITE] http_chunked, write {taken} body bytes, {_remaining} bytes in chunk remain"));
        _part = _remaining == 0 ? Part.DataEnd : Part.Data;
        return bytes[taken..];
    }

    private ReadOnlySpan<byte> TakeLineBytes(List<string> lines, ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)'\n');
        int taken = end < 0 ? bytes.Length : end + 1;
        _line.AddRange(bytes[..taken]);
        if (end >= 0)
        {
            TakeLine(lines, Encoding.Latin1.GetString([.. _line]));
            _line.Clear();
        }

        return bytes[taken..];
    }

    private void TakeLine(List<string> lines, string line)
    {
        switch (_part)
        {
            case Part.SizeLine:
                StartChunk(lines, line);
                break;
            case Part.DataEnd:
                _part = Part.SizeLine;
                break;
            default:
                TakeTrailer(lines, line);
                break;
        }
    }

    private void StartChunk(List<string> lines, string line)
    {
        string size = line.Split(';', 2)[0].Trim();
        if (!long.TryParse(size, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _remaining) || _remaining < 0)
        {
            // The transfer's decoder reports the bad size; no more of curl's lines follow it.
            _part = Part.Done;
            return;
        }

        _part = _remaining == 0 ? Part.Trailer : Part.Data;
        if (_part == Part.Data)
        {
            lines.Add(Invariant($"[WRITE] http_chunked, chunk start of {_remaining} bytes"));
        }
    }

    // An empty line ends the body; every other line is a trailer, which curl passes on as a header.
    private void TakeTrailer(List<string> lines, string line)
    {
        if (line is "\r\n" or "\n")
        {
            lines.Add("[WRITE] http_chunk, response complete");
            _part = Part.Done;
            return;
        }

        int length = line.Length;
        lines.Add(Invariant($"[WRITE] header_collect pushed(type=2, len={length}) -> 0"));
        lines.Add(Invariant($"[WRITE] [OUT] wrote {length} header bytes, type=3 -> {length}"));
        lines.Add(Invariant($"[WRITE] download_write header(type=44, blen={length}) -> 0"));
        lines.Add($"[WRITE] wrote trailer '{line}'");
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

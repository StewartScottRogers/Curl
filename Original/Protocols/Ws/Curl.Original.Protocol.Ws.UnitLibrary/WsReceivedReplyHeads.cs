using System.Net;
using System.Text;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// The lines of the upgrade reply's heads read so far, interim heads included, and what their last status line said:
/// what curl has already written to <c>-D</c> and reports when the reply fails or <c>-m</c> ends it (STD-540).
/// </summary>
internal sealed class WsReceivedReplyHeads
{
    private readonly List<byte> bytes = [];

    private int lastHeadStart;

    /// <summary>Gets the bytes of the head the last status line began.</summary>
    internal byte[] LastHead => [.. bytes.Skip(lastHeadStart)];

    /// <summary>Gets how many bytes have been read, <c>%{size_header}</c>.</summary>
    internal int Length => bytes.Count;

    /// <summary>Gets the status code of the last status line read, 0 when there is none.</summary>
    internal int StatusCode { get; private set; }

    /// <summary>Gets the HTTP version the last status line is taken as, <c>%{http_version}</c>.</summary>
    internal Version HttpVersion { get; private set; } = System.Net.HttpVersion.Version11;

    /// <summary>Gets a value indicating whether the head being read has a line after its status line.</summary>
    internal bool HasHeaderLine => bytes.IndexOf((byte)'\n', lastHeadStart) < bytes.Count - 1;

    /// <summary>
    /// Gets or sets the bytes received and not yet kept: a line still arriving, or a whole colon-less header line whose
    /// next byte has not said whether it is continued, with anything of that continuation.
    /// </summary>
    internal ReadOnlyMemory<byte> Unkept { get; set; }

    /// <summary>Takes a head's status line, without its line ending, before the line is added.</summary>
    /// <param name="statusLine">The status line.</param>
    /// <exception cref="WsTransferException">curl refuses the line, which is then not added.</exception>
    internal void StartHead(string statusLine)
    {
        StatusCode = WsStatusLine.ParseStatusCode(statusLine);
        HttpVersion = WsStatusLine.VersionTakenFrom(statusLine);
        lastHeadStart = bytes.Count;
    }

    /// <summary>
    /// Gets what tells whether curl refuses a head of this status and these bytes, so the reader ends it as soon as a
    /// byte of the next line shows its last line whole (BL-7447). By default no head is refused.
    /// </summary>
    internal Func<int, byte[], bool> RefusesHead { get; init; } = static (_, _) => false;

    /// <summary>Gets where the current head's last header line starts, or <see cref="Length" /> when it ends in none.</summary>
    internal int LastHeaderLineStart
    {
        get
        {
            byte[] head = LastHead;
            int start = head.Length == 0 ? 0 : head.AsSpan(0, head.Length - 1).LastIndexOf((byte)'\n') + 1;
            return start == 0 || head.AsSpan(start).TrimEnd("\r\n"u8).IsEmpty ? Length : lastHeadStart + start;
        }
    }

    /// <summary>Adds one line, its line ending included, or the lone carriage return a close left.</summary>
    /// <param name="line">The line.</param>
    internal void Add(ReadOnlySpan<byte> line)
    {
        if (HasHeaderLine && !line.IsEmpty && WsUpgradeResponseReader.IsBlankStart(line) && LastHeaderHasColon)
        {
            Unfold(line);
            return;
        }

        bytes.AddRange(line);
    }

    // curl refuses a colon-less header line as it stands, whatever continues it.
    private bool LastHeaderHasColon => LastHead.AsSpan(LastHeaderLineStart - lastHeadStart).Contains((byte)':');

    /// <summary>Gives the last head's bytes before <paramref name="length" /> bytes read.</summary>
    /// <param name="length">How many of all the bytes read.</param>
    /// <returns>A copy of them.</returns>
    internal byte[] LastHeadBefore(int length) => [.. LastHead.Take(length - lastHeadStart)];

    // As curl unfolds a continuation line: it joins the header before it, that header's line ending and trailing blanks
    // and the line's leading blanks becoming one space (measured, BL-7051).
    private void Unfold(ReadOnlySpan<byte> line)
    {
        CutTo(lastHeadStart + LastHead.AsSpan().TrimEnd(" \t\r\n"u8).Length);
        bytes.Add((byte)' ');
        bytes.AddRange(line.TrimStart(" \t"u8));
    }

    /// <summary>
    /// Adds an unfinished header line ending in a carriage return to the current head, as curl 8.24.0 takes it
    /// (measured, BL-7443): one with a colon as a header of its own, one starting with a blank folded into the header
    /// before it. A lone carriage return begins the empty line, and any other line is not added.
    /// </summary>
    /// <param name="line">The bytes after the last whole line.</param>
    /// <param name="start">Where the header the line belongs to starts.</param>
    /// <returns><see langword="true" /> when the line was added.</returns>
    internal bool TryAddHeaderCutAfterCarriageReturn(ReadOnlySpan<byte> line, out int start)
    {
        start = Length;
        if (line.Length < 2 || line[^1] != (byte)'\r')
        {
            return false;
        }

        if (WsUpgradeResponseReader.IsBlankStart(line))
        {
            return TryFold(line, ref start);
        }

        if (line.StartsWith("HTTP/"u8) || !line.Contains((byte)':'))
        {
            return false;
        }

        Add(line);
        return true;
    }


    private bool TryFold(ReadOnlySpan<byte> line, ref int start)
    {
        int lastLineStart = LastHeaderLineStart;
        if (lastLineStart == Length)
        {
            return false;
        }

        start = lastLineStart;
        Add(line);
        return true;
    }

    /// <summary>Drops every byte from <paramref name="length" /> on: a refused header line and what follows it.</summary>
    /// <param name="length">How many bytes to keep.</param>
    internal void CutTo(int length) => bytes.RemoveRange(length, bytes.Count - length);

    /// <summary>Gives the first <paramref name="length" /> bytes read.</summary>
    /// <param name="length">How many bytes.</param>
    /// <returns>A copy of them.</returns>
    internal byte[] BytesBefore(int length) => [.. bytes.GetRange(0, length)];

    /// <summary>Gives every byte read.</summary>
    /// <returns>A copy of them.</returns>
    internal byte[] ToArray() => [.. bytes];
}

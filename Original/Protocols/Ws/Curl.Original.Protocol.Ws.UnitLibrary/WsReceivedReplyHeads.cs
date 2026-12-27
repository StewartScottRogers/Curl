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

    /// <summary>Adds one line, its line ending included, or the lone carriage return a close left.</summary>
    /// <param name="line">The line.</param>
    internal void Add(ReadOnlySpan<byte> line) => bytes.AddRange(line);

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

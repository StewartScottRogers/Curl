namespace Curl.Networking;

/// <summary>
/// Counts the bytes of one CONNECT or CONNECT-UDP reply's head as curl 8.24.0 holds them against its total limit: the
/// lines it has taken, each with its continuations unfolded (measured on Windows and Linux, BL-7637). Each line is
/// unfolded once, however often the count is asked for.
/// </summary>
internal sealed class ConnectReplyHeadSize
{
    private int _countedBytes;
    private int _unfoldedBytes;

    /// <summary>
    /// Gets how many bytes the lines before <paramref name="endedBytes" /> hold unfolded.
    /// </summary>
    /// <param name="header">The bytes of the head read so far.</param>
    /// <param name="endedBytes">A length that ends with a line's line feed, after which no continuation of that line comes.</param>
    /// <returns>The bytes counted, which never go down.</returns>
    public int Through(List<byte> header, int endedBytes)
    {
        if (endedBytes > _countedBytes)
        {
            var lines = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(header)[_countedBytes..endedBytes];
            _unfoldedBytes += ConnectTunnelVerboseLines.UnfoldedHead(lines).Length;
            _countedBytes = endedBytes;
        }

        return _unfoldedBytes;
    }
}

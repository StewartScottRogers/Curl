using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Writes one CONNECT or CONNECT-UDP reply's head to the transfer's header output: the status line once the first byte of
/// the next line shows that no continuation folds onto it, so an output that fails ends the transfer there with exit 23,
/// as curl 8.24.0 does however much of the reply is still to come (measured on Windows and Linux, BL-7619, BL-7623), and
/// the rest once the head has been read. A folded status line is written with the rest, unfolded.
/// </summary>
/// <param name="output">Takes the head, or <see langword="null" /> when nothing does.</param>
internal sealed class ConnectReplyHeadOutput(IConnectReplyHeadWritingEvents? output)
{
    private int _writtenBytes;
    private bool _isStatusLineDecided;

    /// <summary>
    /// Writes the reply's first line when the byte just read is the first after it, does not fold onto it, and the line is
    /// an HTTP status line; does nothing otherwise. It is to be called after every byte, and does a fixed amount of work
    /// at each, apart from the one write.
    /// </summary>
    /// <param name="header">The bytes of the head read so far.</param>
    /// <param name="endedBytes">How many of them make up lines that have ended.</param>
    /// <returns>The reply that ends the tunnel when the output failed, else <see langword="null" />.</returns>
    public async ValueTask<HttpProxyTunnelReply?> WriteStatusLineAsync(IReadOnlyList<byte> header, int endedBytes)
    {
        if (!IsFirstByteAfterTheFirstLine(header, endedBytes) || !IsUnfoldedStatusLine(header, endedBytes))
        {
            return null;
        }

        var statusLine = new byte[endedBytes];
        for (var index = 0; index < endedBytes; index++)
        {
            statusLine[index] = header[index];
        }

        // Not cancellable: curl waits for its write, and a time limit must not leave the line half written.
        return await WriteAsync(statusLine, CancellationToken.None).ConfigureAwait(false) is { } failed
            ? failed with { RefusedLine = statusLine }
            : null;
    }

    // True once, on the call for the byte that follows the first line, and never when nothing takes the head.
    private bool IsFirstByteAfterTheFirstLine(IReadOnlyList<byte> header, int endedBytes)
    {
        if (output is null || _isStatusLineDecided || endedBytes == 0 || header.Count == endedBytes)
        {
            return false;
        }

        _isStatusLineDecided = true;
        return true;
    }

    private static bool IsUnfoldedStatusLine(IReadOnlyList<byte> header, int endedBytes) =>
        header[endedBytes] is not ((byte)' ' or (byte)'\t')
        && endedBytes > 5
        && IsHttpStatusLine(header);

    // Whether a first line of more than five bytes begins "HTTP/"; spelled out so that only those are read.
    private static bool IsHttpStatusLine(IReadOnlyList<byte> header) =>
        header[0] == 'H' && header[1] == 'T' && header[2] == 'T' && header[3] == 'P' && header[4] == '/';

    /// <summary>
    /// Writes what <see cref="WriteStatusLineAsync" /> has not written of the head.
    /// </summary>
    /// <param name="storedHead">The whole head as it is stored.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>The reply that ends the tunnel when the output failed, else <see langword="null" />.</returns>
    public ValueTask<HttpProxyTunnelReply?> WriteRestAsync(byte[] storedHead, CancellationToken cancellationToken) =>
        WriteAsync(storedHead.AsMemory(Math.Min(_writtenBytes, storedHead.Length)), cancellationToken);

    private async ValueTask<HttpProxyTunnelReply?> WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        if (output is null || bytes.IsEmpty)
        {
            return null;
        }

        try
        {
            await output.WriteConnectReplyHeadAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The output has said which of its files failed; this is curl's line and exit code for the write.
            return HttpProxyTunnelReply.Failed(string.Create(CultureInfo.InvariantCulture, $"client returned ERROR on write of {bytes.Length} bytes")) with
            {
                FailureExitCode = CurlExitCode.WriteError,
            };
        }

        _writtenBytes += bytes.Length;
        return null;
    }
}

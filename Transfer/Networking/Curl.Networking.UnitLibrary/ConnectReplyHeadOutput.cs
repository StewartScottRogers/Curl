using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Writes one CONNECT or CONNECT-UDP reply's head to the transfer's header output: the status line as soon as it has
/// ended, so an output that fails ends the transfer there with exit 23, as curl 8.24.0 does however much of the reply
/// is still to come (measured on Windows and Linux, BL-7619), and the rest once the head has been read.
/// </summary>
/// <param name="output">Takes the head, or <see langword="null" /> when nothing does.</param>
internal sealed class ConnectReplyHeadOutput(IConnectReplyHeadWritingEvents? output)
{
    private int _writtenBytes;

    /// <summary>
    /// Writes the reply's first line when it has just ended and is an HTTP status line; does nothing otherwise.
    /// </summary>
    /// <param name="header">The bytes of the head read so far.</param>
    /// <param name="endedBytes">How many of them make up lines that have ended.</param>
    /// <returns>The reply that ends the tunnel when the output failed, else <see langword="null" />.</returns>
    public async ValueTask<HttpProxyTunnelReply?> WriteStatusLineAsync(List<byte> header, int endedBytes)
    {
        if (_writtenBytes > 0 || endedBytes == 0 || !header.Take(5).SequenceEqual("HTTP/"u8.ToArray()))
        {
            return null;
        }

        byte[] statusLine = [.. header.Take(endedBytes)];

        // Not cancellable: curl waits for its write, and a time limit must not leave the line half written.
        return await WriteAsync(statusLine, CancellationToken.None).ConfigureAwait(false) is { } failed
            ? failed with { RefusedLine = statusLine }
            : null;
    }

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

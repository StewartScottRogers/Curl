using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Sends a tunnel request (CONNECT) to an HTTP or HTTPS proxy, and turns a send the socket refuses
/// into the tunnel's failure instead of letting it escape as exit 2 (STD-310).
/// </summary>
/// <remarks>
/// An HTTPS proxy that wants a client certificate under TLS 1.3 learns it got none only after the
/// client's handshake has finished: it sends a <c>certificate_required</c> alert and closes, and the
/// reset can reach the client before its CONNECT is written. curl 8.23.0's OpenSSL build then reads
/// the alert still waiting on the socket and fails with it, exit 56 (measured in
/// <c>i81b4u/byo-curl:8.23.0-2026120101</c>, BL-6444 Notes); so the failed send reads once for such a
/// pending alert, and fails as a send failure, exit 55, only when there is none.
/// </remarks>
internal static class HttpProxyTunnelRequestSender
{
    /// <summary>Writes and flushes <paramref name="request" /> on <paramref name="connection" />.</summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="request">The tunnel request's bytes.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>
    /// <see langword="null" /> once the request is sent. When the write fails with a socket error:
    /// the exit 56 failure carrying the message of the TLS alert a read then meets
    /// (<see cref="MissingCloseNotifyException" />), or else exit 55 with
    /// <see cref="CurlSocketErrorText.SendFailure(IOException)" />'s <c>Send failure: ...</c>. Any other
    /// exception escapes.
    /// </returns>
    public static async ValueTask<HttpProxyTunnelReply?> SendAsync(IConnection connection, ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (IOException failure) when (CurlSocketErrorText.SendFailure(failure) is { } sendFailure)
        {
            return await PendingAlertTextAsync(connection, cancellationToken).ConfigureAwait(false) is { } alertText
                ? HttpProxyTunnelReply.Failed(alertText)
                : HttpProxyTunnelReply.Failed(sendFailure) with { FailureExitCode = CurlExitCode.SendError };
        }
    }

    /// <summary>
    /// Reads once from a connection whose write failed, and gives the message of the TLS alert (or the end
    /// without <c>close_notify</c>) the read meets.
    /// </summary>
    /// <param name="connection">The connection whose write failed.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The alert's message, or <see langword="null" /> when the read meets anything else.</returns>
    internal static async ValueTask<string?> PendingAlertTextAsync(IConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            await connection.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false);
        }
        catch (MissingCloseNotifyException alert)
        {
            return alert.Message;
        }
        catch (IOException)
        {
            // A plain reset: the send failure stands.
        }

        return null;
    }
}

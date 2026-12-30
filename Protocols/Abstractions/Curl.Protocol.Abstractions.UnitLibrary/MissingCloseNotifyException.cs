namespace Curl.Protocol.Abstractions;

/// <summary>
/// The <see cref="IOException" /> a secure <see cref="IConnection" /> throws when a read
/// finds the TLS connection ended without the server's <c>close_notify</c>, carrying the
/// message the platform's curl build prints for it (ADR-0157, ADR-0221).
/// </summary>
/// <remarks>
/// Every curl build fails such a read with exit 56 (<see cref="ExitCode" />),
/// whether or not the transfer knew how many bytes were still to come; a read that ends at
/// the server's <c>close_notify</c> returns 0 instead. Protocol handlers report the message
/// as the transfer's exit 56 failure.
/// </remarks>
/// <param name="message">
/// The message curl prints, such as
/// <c>schannel: server closed abruptly (missing close_notify)</c>.
/// </param>
public sealed class MissingCloseNotifyException(string message) : IOException(message), IReceiveFailureVerboseLines
{
    /// <summary>
    /// Gets the exit code curl gives the read: <see cref="CurlExitCode.RecvError" />, or <see cref="CurlExitCode.SslConnectError" />
    /// for a malformed handshake message that the Schannel build met once connected (BL-7414, ADR-1991).
    /// </summary>
    public CurlExitCode ExitCode { get; init; } = CurlExitCode.RecvError;

    /// <summary>
    /// Gets whether the read met the end of the connection with no <c>close_notify</c> and nothing else: no alert and no
    /// failed read. A protocol that only waits for the peer to close takes such an end as the close (ADR-2006).
    /// </summary>
    public bool IsEndWithoutCloseNotify { get; init; }

    /// <summary>
    /// Gets the failed read this exception words, when the read threw one, so that a socket error in it can still be worded as a
    /// failed send's (BL-7643); <see langword="null" /> when the connection only ended, or the message stands for something else.
    /// </summary>
    public IOException? ReadFailure { get; init; }

    /// <inheritdoc />
    public IReadOnlyList<string> VerboseLines { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<string> RefusedSendVerboseLines { get; init; } = [];
}

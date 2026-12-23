using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Ends a WebSocket transfer with a curl exit code and the message curl prints for it;
/// <see cref="WsProtocolHandler" /> turns it into a failed <see cref="TransferResult" />.
/// </summary>
/// <param name="exitCode">The exit code the transfer ends with.</param>
/// <param name="message">The message curl prints after <c>curl: (n) </c>.</param>
internal sealed class WsTransferException(CurlExitCode exitCode, string message) : Exception(message)
{
    /// <summary>
    /// Gets the reply head lines read before a head limit ended the transfer, which curl has already written and
    /// reported (STD-538); <see langword="null" /> for any other failure.
    /// </summary>
    internal byte[]? ReceivedHeads { get; init; }

    /// <summary>Gets the status code of the last status line in <see cref="ReceivedHeads" />, 0 when it has none.</summary>
    internal int StatusCode { get; init; }

    /// <summary>Gets the exit code the transfer ends with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;

    /// <summary>
    /// Gets a value indicating whether a received frame broke the protocol, which curl 8.21.0's
    /// <c>-v</c> follows with its <c>[WS] decode frame error</c> and <c>[WS] decode payload
    /// error</c> lines (BL-813).
    /// </summary>
    internal bool IsFrameViolation { get; init; }
}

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
    /// <summary>Gets the exit code the transfer ends with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;

    /// <summary>
    /// Gets a value indicating whether a received frame broke the protocol, which curl 8.21.0's
    /// <c>-v</c> follows with its <c>[WS] decode frame error</c> and <c>[WS] decode payload
    /// error</c> lines (BL-813).
    /// </summary>
    internal bool IsFrameViolation { get; init; }

    /// <summary>Gets what came of a status line the close cut, which <c>-v</c> shows before the failure.</summary>
    internal byte[] CutStatusLine { get; init; } = [];

    /// <summary>Gets what came of a status line refused after an interim head, which <c>-v</c> shows after the failure.</summary>
    internal byte[] RefusedStatusLine { get; init; } = [];

    /// <summary>
    /// Gets the part of <see cref="RefusedStatusLine" /> curl keeps in <c>-D</c> and <c>%{size_header}</c>: all of it
    /// when it begins with a CR or LF, else none (measured, BL-7403).
    /// </summary>
    internal byte[] KeptStatusBytes => RefusedStatusLine is [(byte)'\r' or (byte)'\n', ..] ? RefusedStatusLine : [];
}

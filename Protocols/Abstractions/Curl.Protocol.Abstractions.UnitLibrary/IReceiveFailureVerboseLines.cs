namespace Curl.Protocol.Abstractions;

/// <summary>
/// A failed receive that carries the <c>-v</c> lines curl's build writes for it besides its message, for the protocol
/// that fails the transfer with it to report. A protocol that takes the failed read as the end writes none of them.
/// </summary>
public interface IReceiveFailureVerboseLines
{
    /// <summary>Gets the lines, in the order they are written, without the <c>* </c> prefix.</summary>
    IReadOnlyList<string> VerboseLines { get; }

    /// <summary>
    /// Gets the lines curl's build writes when it next writes to the connection and is refused, as curl's HTTP/2 does
    /// on its way out.
    /// </summary>
    IReadOnlyList<string> RefusedSendVerboseLines { get; }

    /// <summary>
    /// Gets the header of the record curl's build makes for that write, traced before the write is refused, or
    /// <see langword="null" /> when none is made.
    /// </summary>
    TlsMessageEvent? RefusedSendRecordHeader => null;
}

namespace Curl.Protocol.Abstractions;

/// <summary>
/// A failed receive that carries the <c>-v</c> lines curl's build writes for it besides its message, for the protocol
/// that fails the transfer with it to report. A protocol that takes the failed read as the end writes none of them.
/// </summary>
public interface IReceiveFailureVerboseLines
{
    /// <summary>Gets the lines, in the order they are written, without the <c>* </c> prefix.</summary>
    IReadOnlyList<string> VerboseLines { get; }
}

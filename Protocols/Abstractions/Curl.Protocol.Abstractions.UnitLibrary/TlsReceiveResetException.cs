namespace Curl.Protocol.Abstractions;

/// <summary>
/// A socket error that failed a read over TLS, carrying the TLS backend's <c>-v</c> lines for it. It holds the failed
/// read's own inner <see cref="System.Net.Sockets.SocketException" />, so it words and numbers the failure as before.
/// </summary>
/// <param name="failure">The read's failure.</param>
/// <param name="verboseLines">The backend's lines, written after the failure's own.</param>
public sealed class TlsReceiveResetException(IOException failure, IReadOnlyList<string> verboseLines)
    : IOException(failure.Message, failure.InnerException), IReceiveFailureVerboseLines
{
    /// <inheritdoc />
    public IReadOnlyList<string> VerboseLines { get; } = verboseLines;

    /// <inheritdoc />
    public IReadOnlyList<string> RefusedSendVerboseLines { get; init; } = [];

    /// <inheritdoc />
    public TlsMessageEvent? RefusedSendRecordHeader { get; init; }
}

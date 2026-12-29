namespace Curl.Protocol.Abstractions;

/// <summary>
/// A socket error that failed a read over TLS, carrying the TLS backend's <c>-v</c> lines for it. The socket error stays
/// inside it, so it words and numbers the failure as before.
/// </summary>
/// <param name="failure">The read's failure.</param>
/// <param name="verboseLines">The backend's lines, written after the failure's own.</param>
public sealed class TlsReceiveResetException(IOException failure, IReadOnlyList<string> verboseLines)
    : IOException(failure.Message, failure), IReceiveFailureVerboseLines
{
    /// <inheritdoc />
    public IReadOnlyList<string> VerboseLines { get; } = verboseLines;
}

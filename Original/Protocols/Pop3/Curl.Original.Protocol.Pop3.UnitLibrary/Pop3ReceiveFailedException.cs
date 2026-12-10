using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Ends a POP3 transfer when a read of the message body fails, as a TCP reset does: curl ends
/// it with exit 56 and <c>Recv failure: &lt;words&gt;</c> (STD-412), where a clean close from
/// the server only ends the body.
/// </summary>
/// <param name="failure">What the connection threw.</param>
internal sealed class Pop3ReceiveFailedException(IOException failure)
    : Exception(CurlSocketErrorText.ReceiveFailure(failure) ?? Pop3SessionMessages.ReceiveFailed, failure);

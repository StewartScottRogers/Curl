using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Ends an IMAP transfer when a piece of the <c>APPEND</c> message cannot be written to the connection, as a TCP reset
/// does: exit 55 with curl's <c>Send failure: &lt;words&gt;</c> for a socket error, and <c>Failed sending data to the
/// peer</c>, <c>CURLE_SEND_ERROR</c>'s own text, for a failure with no socket error in it (STD-440).
/// </summary>
/// <param name="failure">What the connection threw.</param>
internal sealed class ImapSendFailedException(IOException failure)
    : Exception(CurlSocketErrorText.SendFailure(failure) ?? ImapSessionMessages.SendFailed, failure);

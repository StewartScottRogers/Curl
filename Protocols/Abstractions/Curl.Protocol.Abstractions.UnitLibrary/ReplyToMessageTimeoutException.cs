namespace Curl.Protocol.Abstractions;

/// <summary>
/// Ends a mail protocol's conversation when the server sent nothing, after the whole message was
/// sent, for the reply that ends it (SMTP's reply to the end of the data, IMAP's completion of
/// <c>APPEND</c>): exit 28 with curl 8.24.0's <c>Timeout was reached</c>, where every other
/// stalled wait says <c>server response timeout</c> (STD-515).
/// </summary>
public sealed class ReplyToMessageTimeoutException() : ServerResponseTimeoutException(MessageTextAfterMessage)
{
    /// <summary>curl 8.24.0's message for a timeout while waiting for the reply to the sent message.</summary>
    public const string MessageTextAfterMessage = "Timeout was reached";
}

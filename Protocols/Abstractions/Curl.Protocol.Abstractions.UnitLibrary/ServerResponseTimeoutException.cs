namespace Curl.Protocol.Abstractions;

/// <summary>
/// Ends a mail protocol's conversation when the server sent nothing for the whole of the server
/// response timeout: curl's pingpong timeout, exit 28 with <c>server response timeout</c>
/// (<c>PINGPONG_TIMEOUT_MS</c>, 60 seconds by default; STD-439). A wait for the reply to the
/// message itself ends as <see cref="ReplyToMessageTimeoutException" /> instead.
/// </summary>
public class ServerResponseTimeoutException(string message) : Exception(message)
{
    /// <summary>curl's message for the timeout.</summary>
    public const string MessageText = "server response timeout";

    /// <summary>Initializes the exception with curl's <c>server response timeout</c> message.</summary>
    public ServerResponseTimeoutException()
        : this(MessageText)
    {
    }
}

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Ends a mail protocol's conversation when the server sent nothing for the whole of the server
/// response timeout: curl's pingpong timeout, exit 28 with <c>server response timeout</c>
/// (<c>PINGPONG_TIMEOUT_MS</c>, 60 seconds by default; STD-439).
/// </summary>
public sealed class ServerResponseTimeoutException() : Exception(MessageText)
{
    /// <summary>curl's message for the timeout.</summary>
    public const string MessageText = "server response timeout";
}

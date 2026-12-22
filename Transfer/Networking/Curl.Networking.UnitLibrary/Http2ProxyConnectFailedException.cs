namespace Curl.Networking;

/// <summary>
/// Thrown when an HTTP/2 proxy ends or breaks the exchange of a CONNECT before answering it, carrying the message
/// of curl's exit 56 failure (STD-523).
/// </summary>
/// <param name="message">The message curl prints.</param>
internal sealed class Http2ProxyConnectFailedException(string message) : Exception(message);

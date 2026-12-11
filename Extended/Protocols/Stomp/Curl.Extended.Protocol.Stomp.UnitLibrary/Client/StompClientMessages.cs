namespace Curl.Extended.Protocol.Stomp.Client;

/// <summary>The error messages a STOMP transfer ends with (ADR-1059).</summary>
internal static class StompClientMessages
{
    /// <summary>The URL names no destination.</summary>
    internal const string NoDestination = "No STOMP destination found in the URL";

    /// <summary>The URL's destination decodes to bytes that are not valid UTF-8.</summary>
    internal const string DestinationNotUtf8 = "The STOMP destination in the URL is not valid UTF-8";

    /// <summary>The connection ended where a frame was due.</summary>
    internal const string Disconnected = "Connection disconnected";

    /// <summary>The broker answered the <c>SEND</c> with neither <c>RECEIPT</c> nor <c>ERROR</c> in time (ADR-1606).</summary>
    internal const string NoSendReceipt = "STOMP broker sent no receipt for the SEND: the message may not have been stored";

    /// <summary>Sending <paramref name="command"/> failed.</summary>
    internal static string SendFailed(string command) => $"Failed sending STOMP {command} frame";

    /// <summary>The server sent an <c>ERROR</c> frame with <paramref name="message"/>, its <c>message</c> header.</summary>
    internal static string ServerError(string? message) => $"STOMP server sent ERROR: {message}";

    /// <summary>The server sent an <c>ERROR</c> frame with <paramref name="message"/> and a non-empty body, <paramref name="body"/> (ADR-1285).</summary>
    internal static string ServerError(string? message, string body) => $"STOMP server sent ERROR: {message}: {body}";

    /// <summary>The server sent a frame the exchange did not expect.</summary>
    internal static string UnexpectedFrame(string command) => $"Unexpected STOMP {command} frame";

    /// <summary>The server answered with a version other than 1.2.</summary>
    internal static string UnsupportedVersion(string? version) => $"STOMP server speaks version {version ?? "1.0"}, not 1.2";

    /// <summary>Writing <paramref name="length"/> bytes to the output failed.</summary>
    internal static string OutputWriteFailed(int length) => $"Failure writing output to destination, passed {length} returned 0";
}

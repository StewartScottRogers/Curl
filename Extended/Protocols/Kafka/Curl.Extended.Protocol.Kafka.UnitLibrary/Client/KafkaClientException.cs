using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>Ends a Kafka transfer with the exit code ADR-1076 gives the failure.</summary>
/// <remarks>The message's control characters are escaped, as it can carry the server's text (BL-7228).</remarks>
internal sealed class KafkaClientException(CurlExitCode exitCode, string message) : Exception(ServerTextEscaping.EscapeControlCharacters(message))
{
    /// <summary>The exit code the transfer ends with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;
}

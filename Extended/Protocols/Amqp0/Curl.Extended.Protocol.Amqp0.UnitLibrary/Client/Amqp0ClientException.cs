using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>Ends an AMQP 0-9-1 transfer with the exit code ADR-1060 gives the failure.</summary>
/// <remarks>The message's control characters are escaped, as it can carry the server's text (BL-7228).</remarks>
internal sealed class Amqp0ClientException(CurlExitCode exitCode, string message) : Exception(ServerTextEscaping.EscapeControlCharacters(message))
{
    /// <summary>The exit code the transfer ends with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;
}

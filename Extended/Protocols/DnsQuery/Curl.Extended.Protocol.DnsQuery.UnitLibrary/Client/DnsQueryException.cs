using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.Client;

/// <summary>A DNS query that failed, with the exit code curl ends with (ADR-1140).</summary>
/// <remarks>The message's control characters are escaped, as it can carry the server's text (BL-7228).</remarks>
/// <param name="exitCode">The exit code.</param>
/// <param name="message">The message curl prints.</param>
internal sealed class DnsQueryException(CurlExitCode exitCode, string message) : Exception(ServerTextEscaping.EscapeControlCharacters(message))
{
    /// <summary>Gets the exit code.</summary>
    public CurlExitCode ExitCode { get; } = exitCode;
}

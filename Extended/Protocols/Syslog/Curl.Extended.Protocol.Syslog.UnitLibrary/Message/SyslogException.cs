using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Message;

/// <summary>A syslog transfer that cannot be made, with the exit code curl ends with.</summary>
/// <remarks>The message's control characters are escaped, as it can carry text from the URL.</remarks>
/// <param name="exitCode">The exit code.</param>
/// <param name="message">The message curl prints.</param>
internal sealed class SyslogException(CurlExitCode exitCode, string message)
    : Exception(ServerTextEscaping.EscapeControlCharacters(message))
{
    /// <summary>Gets the exit code.</summary>
    public CurlExitCode ExitCode { get; } = exitCode;
}

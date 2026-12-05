using System.Text;

namespace Curl.Authentication;

/// <summary>
/// Chooses the encoding that turns a user name, password or token into the bytes the
/// platform's curl sends (ADR-0022, ADR-1542).
/// </summary>
public static class CredentialEncoding
{
    /// <summary>
    /// Gets the encoding curl sends command-line text in, on every platform: UTF-8 that keeps
    /// every byte, so a percent-decoded URL credential's bytes outside a valid UTF-8 sequence go
    /// out as they are (<see cref="InvalidUtf8ByteEscapingEncoding" />, CGR-053). Linux and macOS
    /// curl receive their arguments as UTF-8 bytes, and Windows' own curl is a Unicode build that
    /// converts its UTF-16 arguments to UTF-8 (measured on <c>C:\Windows\System32\curl.exe</c>
    /// 8.23.0: <c>-u é:日</c> sends <c>Basic w6k65pel</c>, ADR-1542).
    /// </summary>
    public static Encoding CommandLineText => InvalidUtf8ByteEscapingEncoding.Instance;
}

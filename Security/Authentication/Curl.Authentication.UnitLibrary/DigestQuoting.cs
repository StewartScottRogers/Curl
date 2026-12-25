using System.Text;

namespace Curl.Authentication;

/// <summary>
/// Escapes a value for a quoted string in a Digest answer, as curl 8.21.0's
/// <c>auth_digest_string_quoted</c> does.
/// </summary>
internal static class DigestQuoting
{
    /// <summary>
    /// Puts a backslash before each double quote and backslash, and writes each character
    /// below space, and delete (0x7f), as <c>%</c> and two uppercase hexadecimal digits; bytes
    /// of 0x80 and above are sent as they are, as curl 8.24.0 does.
    /// </summary>
    /// <param name="byteString">One character per byte.</param>
    /// <returns>The escaped text, without the surrounding quotes.</returns>
    internal static string Quote(string byteString)
    {
        StringBuilder quoted = new(byteString.Length);
        foreach (char character in byteString)
        {
            _ = character switch
            {
                '"' or '\\' => quoted.Append('\\').Append(character),
                < ' ' or '\u007f' => quoted.Append('%').Append(((int)character).ToString("X2", System.Globalization.CultureInfo.InvariantCulture)),
                _ => quoted.Append(character),
            };
        }

        return quoted.ToString();
    }

    /// <summary>
    /// Puts a backslash before each double quote and backslash and leaves every other byte as
    /// it is, as the SSPI behind curl's Schannel build writes a user name and realm (BL-3606).
    /// </summary>
    /// <param name="byteString">One character per byte.</param>
    /// <returns>The escaped text, without the surrounding quotes.</returns>
    internal static string QuoteAsSspi(string byteString) =>
        byteString.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}

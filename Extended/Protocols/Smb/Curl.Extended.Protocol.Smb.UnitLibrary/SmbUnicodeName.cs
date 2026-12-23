using System.Text;
using System.Text.Unicode;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// How a share or file name from the URL goes on the wire when the server takes Unicode
/// (ADR-1745): a name that is UTF-8 with a character outside ASCII is sent as UTF-16LE in a
/// message flagged <c>SMB_FLAGS2_UNICODE</c>; any other name is sent as its bytes, as curl
/// 8.21.0 sends every name.
/// </summary>
internal static class SmbUnicodeName
{
    /// <summary>Whether <paramref name="name" /> must be sent as UTF-16LE to reach the server as written.</summary>
    /// <param name="name">The name's bytes, as decoded from the URL.</param>
    /// <returns><see langword="true" /> when it is UTF-8 and holds a byte outside ASCII.</returns>
    public static bool IsNeeded(ReadOnlySpan<byte> name) => !Ascii.IsValid(name) && Utf8.IsValid(name);

    /// <summary>The UTF-16LE bytes of a UTF-8 name, without a terminator.</summary>
    /// <param name="name">The name's UTF-8 bytes.</param>
    /// <returns>The same characters as UTF-16LE.</returns>
    public static byte[] ToUtf16(ReadOnlySpan<byte> name) => Encoding.Unicode.GetBytes(Encoding.UTF8.GetString(name));
}

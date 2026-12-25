using System.Buffers.Binary;
using System.Text;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// The SMB_COM_TREE_CONNECT_ANDX request curl 8.21.0 sends once the session is set up
/// (<c>smb_send_tree_connect</c>): four parameter words with no password, then
/// <c>\\host\share</c> and the service <c>?????</c> (any), each ended by a NUL. A share
/// outside ASCII goes to a server that takes Unicode as a UTF-16LE path (ADR-1745).
/// </summary>
internal static class SmbTreeConnectRequest
{
    /// <summary>The most bytes curl's <c>struct smb_tree_connect</c> holds after its parameter words.</summary>
    public const int MaxByteCount = 1024;

    // Word count, AndX (4), flags (2), password length (2), byte count (2).
    private const int ParametersLength = 11;

    // SMB_WC_TREE_CONNECT_ANDX.
    private const byte WordCount = 0x04;

    private const int ByteCountOffset = 9;

    // SERVICENAME: any type of service.
    private static ReadOnlySpan<byte> ServiceName => "?????"u8;

    /// <summary>
    /// Encodes the request, NetBIOS header first, or refuses it as curl does when its
    /// bytes would pass <see cref="MaxByteCount" />.
    /// </summary>
    /// <param name="hostName">The host name the transfer connected to.</param>
    /// <param name="share">The share's name, as decoded from the URL.</param>
    /// <param name="userId">The UID the session setup response assigned.</param>
    /// <param name="serverTakesUnicode">Whether the negotiate response offered <c>CAP_UNICODE</c>.</param>
    /// <returns>The bytes to send, or <see langword="null" /> when they would not fit.</returns>
    public static byte[]? Encode(string hostName, byte[] share, ushort userId, bool serverTakesUnicode = false)
    {
        bool unicode = serverTakesUnicode && SmbUnicodeName.IsNeeded(share);
        byte[] path = EncodePath(hostName, share, unicode);
        int byteCount = path.Length + ServiceName.Length + 1;
        if (byteCount > MaxByteCount)
        {
            return null;
        }

        var body = new byte[ParametersLength + byteCount];
        body[0] = WordCount;
        body[1] = SmbMessageHeader.NoAndXCommand;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(ByteCountOffset), (ushort)byteCount);
        path.CopyTo(body.AsSpan(ParametersLength));
        ServiceName.CopyTo(body.AsSpan(ParametersLength + path.Length));
        return SmbMessageHeader.Frame(SmbMessageHeader.TreeConnectAndXCommand, userId, 0, body, unicode);
    }

    // \\host\share and its NUL; as UTF-16LE, after the byte that puts it on an even offset
    // from the SMB header. The service name after it is never Unicode.
    private static byte[] EncodePath(string hostName, byte[] share, bool unicode)
    {
        byte[] path = [(byte)'\\', (byte)'\\', .. Encoding.UTF8.GetBytes(hostName), (byte)'\\', .. share];
        return unicode ? [0, .. SmbUnicodeName.ToUtf16(path), 0, 0] : [.. path, 0];
    }
}

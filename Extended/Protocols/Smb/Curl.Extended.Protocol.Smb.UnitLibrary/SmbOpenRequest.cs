using System.Buffers.Binary;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// The SMB_COM_NT_CREATE_ANDX request curl 8.21.0 sends to open the file
/// (<c>smb_send_open</c>): twenty-four parameter words asking for every share mode and,
/// for a download, <c>GENERIC_READ</c> and <c>FILE_OPEN</c>, or for an upload
/// <c>GENERIC_READ | GENERIC_WRITE</c> and <c>FILE_OVERWRITE_IF</c>, which creates the
/// file or truncates it; then the file's path within the share and a NUL. An upload that
/// adds to the file (<c>-a</c>, <c>-C</c>; ADR-1694) asks instead for <c>FILE_OPEN_IF</c>,
/// which creates a missing file and truncates nothing, and shares it for reading only.
/// A path outside ASCII goes to a server that takes Unicode as UTF-16LE (ADR-1745).
/// </summary>
internal static class SmbOpenRequest
{
    /// <summary>The most bytes curl's <c>struct smb_nt_create</c> holds after its parameter words.</summary>
    public const int MaxByteCount = 1024;

    // Word count, AndX (4), reserved, name length (2), flags (4), root FID (4), access (4),
    // allocation size (8), attributes (4), share access (4), disposition (4), create options
    // (4), impersonation (4), security flags, byte count (2).
    private const int ParametersLength = 51;

    // SMB_WC_NT_CREATE_ANDX.
    private const byte WordCount = 0x18;

    private const int NameLengthOffset = 6;
    private const int AccessOffset = 16;
    private const int ShareAccessOffset = 32;
    private const int CreateDispositionOffset = 36;
    private const int ByteCountOffset = 49;

    // SMB_GENERIC_READ.
    private const uint GenericRead = 0x80000000;

    // SMB_GENERIC_READ | SMB_GENERIC_WRITE.
    private const uint GenericReadWrite = 0xc0000000;

    // SMB_FILE_SHARE_ALL.
    private const uint ShareAll = 0x07;

    // SMB_FILE_OPEN.
    private const uint FileOpen = 0x01;

    // FILE_SHARE_READ: no other client may write while the end of the file is being added to.
    private const uint ShareReadOnly = 0x01;

    // SMB_FILE_OPEN_IF.
    private const uint FileOpenIf = 0x03;

    // SMB_FILE_OVERWRITE_IF.
    private const uint FileOverwriteIf = 0x05;

    /// <summary>
    /// Encodes the request, NetBIOS header first, or refuses it as curl does when its
    /// bytes would pass <see cref="MaxByteCount" />.
    /// </summary>
    /// <param name="filePath">The file's path within the share, <c>\</c>-separated.</param>
    /// <param name="userId">The UID the session setup response assigned.</param>
    /// <param name="treeId">The TID the tree connect response assigned.</param>
    /// <param name="purpose">Whether the file is opened to be read, replaced or added to.</param>
    /// <param name="serverTakesUnicode">Whether the negotiate response offered <c>CAP_UNICODE</c>.</param>
    /// <returns>The bytes to send, or <see langword="null" /> when they would not fit.</returns>
    public static byte[]? Encode(byte[] filePath, ushort userId, ushort treeId, SmbOpenPurpose purpose, bool serverTakesUnicode = false)
    {
        bool unicode = serverTakesUnicode && SmbUnicodeName.IsNeeded(filePath);
        byte[] bytes = TerminatedPath(filePath, unicode);
        int byteCount = bytes.Length;
        if (byteCount > MaxByteCount)
        {
            return null;
        }

        var body = new byte[ParametersLength + byteCount];
        Span<byte> parameters = body.AsSpan(0, ParametersLength);
        parameters[0] = WordCount;
        parameters[1] = SmbMessageHeader.NoAndXCommand;
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[NameLengthOffset..], (ushort)NameLength(byteCount, unicode));
        BinaryPrimitives.WriteUInt32LittleEndian(parameters[AccessOffset..], purpose == SmbOpenPurpose.Read ? GenericRead : GenericReadWrite);
        BinaryPrimitives.WriteUInt32LittleEndian(parameters[ShareAccessOffset..], purpose == SmbOpenPurpose.Append ? ShareReadOnly : ShareAll);
        BinaryPrimitives.WriteUInt32LittleEndian(parameters[CreateDispositionOffset..], DispositionOf(purpose));
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[ByteCountOffset..], (ushort)byteCount);
        bytes.CopyTo(body.AsSpan(ParametersLength));
        return SmbMessageHeader.Frame(SmbMessageHeader.NtCreateAndXCommand, userId, treeId, body, unicode);
    }

    // The path and its NUL; as UTF-16LE, after the byte that puts it on an even offset from the
    // SMB header.
    private static byte[] TerminatedPath(byte[] filePath, bool unicode) =>
        unicode ? [0, .. SmbUnicodeName.ToUtf16(filePath), 0, 0] : [.. filePath, 0];

    // The bytes of the path alone, without the pad and the NUL.
    private static int NameLength(int byteCount, bool unicode) => unicode ? byteCount - 3 : byteCount - 1;

    private static uint DispositionOf(SmbOpenPurpose purpose) => purpose switch
    {
        SmbOpenPurpose.Read => FileOpen,
        SmbOpenPurpose.Append => FileOpenIf,
        _ => FileOverwriteIf,
    };
}

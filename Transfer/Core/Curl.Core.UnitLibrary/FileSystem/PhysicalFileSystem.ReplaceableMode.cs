using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Curl.Core.FileSystem;

/// <summary>
/// Whether an opened file is one a <see cref="Curl.Protocol.Abstractions.FileWriteMode.Replace" />
/// open replaces, as libcurl's <c>Curl_fopen</c> asks <c>fstat</c>.
/// </summary>
public sealed partial class PhysicalFileSystem
{
    /// <summary><c>S_IFMT</c>, the bits of a <c>st_mode</c> that hold the file's type.</summary>
    private const int FileTypeBits = 0xF000;

    /// <summary><c>S_IFREG</c>, the type of a regular file.</summary>
    private const int RegularFileType = 0x8000;

    /// <summary>The permission, set-ID and sticky bits of a <c>st_mode</c>.</summary>
    private const int PermissionBits = 0x0FFF;

    /// <summary>
    /// The status reader a platform uses: none on Windows, which opens no file to decide whether
    /// to replace it, and the runtime's <c>fstat</c> shim elsewhere.
    /// </summary>
    /// <param name="isWindows">Whether this is Windows.</param>
    /// <returns>The reader, or <see langword="null" /> on Windows.</returns>
    internal static Func<SafeFileHandle, RegularFileStatus?>? ReplaceableStatusReaderFor(bool isWindows) =>
        isWindows ? null : ReadReplaceableStatus;

    /// <summary>
    /// The mode setter a platform uses, curl's <c>fchmod</c>: none on Windows, which has no Unix modes.
    /// </summary>
    /// <param name="isWindows">Whether this is Windows.</param>
    /// <returns>The setter, or <see langword="null" /> on Windows.</returns>
    internal static Action<SafeFileHandle, UnixFileMode>? ModeSetterFor(bool isWindows) =>
#pragma warning disable CA1416 // Given out only off Windows.
        isWindows ? null : File.SetUnixFileMode;
#pragma warning restore CA1416

    /// <summary>
    /// The check a platform makes of a path before opening it: on Windows whether it names an
    /// existing file, which curl's <c>stat</c> finds regular and which is then replaced
    /// unopened (a directory or a device such as <c>NUL</c> is none); none elsewhere.
    /// </summary>
    /// <param name="isWindows">Whether this is Windows.</param>
    /// <returns>The check, or <see langword="null" /> off Windows.</returns>
    internal static Func<string, bool>? UnopenedReplacementCheckFor(bool isWindows) =>
        isWindows ? File.Exists : null;

    /// <summary>The permission bits and owners of a regular file.</summary>
    /// <param name="mode">The <c>st_mode</c>, the same values on Linux and macOS.</param>
    /// <param name="userId">The <c>st_uid</c>.</param>
    /// <param name="groupId">The <c>st_gid</c>.</param>
    /// <returns>The status, or <see langword="null" /> when the mode is not of a regular file.</returns>
    internal static RegularFileStatus? ReplaceableStatusIn(int mode, uint userId, uint groupId) =>
        (mode & FileTypeBits) == RegularFileType ? new RegularFileStatus((UnixFileMode)(mode & PermissionBits), userId, groupId) : null;

    /// <summary>Reads the status of an opened handle with the runtime's <c>fstat</c>.</summary>
    /// <param name="handle">The opened file.</param>
    /// <returns>As <see cref="ReplaceableStatusIn" />; <see langword="null" /> when <c>fstat</c> fails.</returns>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1368: a thin adapter over an fstat only Linux and macOS have.")]
    private static unsafe RegularFileStatus? ReadReplaceableStatus(SafeFileHandle handle)
    {
        // The runtime's FileStatus starts with four 32-bit fields, Flags, Mode, Uid and Gid, and
        // is under 256 bytes whole; the 64-bit elements align it.
        long* status = stackalloc long[32];
        uint* fields = (uint*)status;

        // The caller holds the stream open, so the descriptor outlives the call.
        return SystemNativeFStat(handle.DangerousGetHandle(), status) == 0 ? ReplaceableStatusIn((int)fields[1], fields[2], fields[3]) : null;
    }

    /// <summary>
    /// The runtime's <c>fstat</c> shim, whose layout is the same on every platform. Its arguments
    /// are blittable, so no marshalling stub is generated.
    /// </summary>
    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_FStat")]
    private static unsafe partial int SystemNativeFStat(nint descriptor, long* status);

    /// <summary>What <c>fstat</c> says of a regular file that a replacement copies or compares.</summary>
    /// <param name="Mode">Its permission, set-ID and sticky bits.</param>
    /// <param name="UserId">Its owner.</param>
    /// <param name="GroupId">Its group.</param>
    internal readonly record struct RegularFileStatus(UnixFileMode Mode, uint UserId, uint GroupId);
}

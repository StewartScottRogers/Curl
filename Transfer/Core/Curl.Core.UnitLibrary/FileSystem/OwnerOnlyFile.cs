using Microsoft.Win32.SafeHandles;

namespace Curl.Core.FileSystem;

/// <summary>
/// Restricts an already open output file that receives credentials to its owner (<c>0600</c>), because a create
/// mode applies only to a file the open creates (ADR-1705). Only a regular file is changed, never a device, pipe
/// or socket such as <c>/dev/null</c>; a file whose mode the process may not change, such as another user's,
/// is left as it is. It changes nothing on Windows.
/// </summary>
public static class OwnerOnlyFile
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode OwnerBits = OwnerReadWrite | UnixFileMode.UserExecute;

    /// <summary>Restricts the file <paramref name="stream"/> writes, when it is a regular file with any access beyond its owner's.</summary>
    /// <param name="stream">The open output; anything but a <see cref="FileStream"/> is left alone.</param>
    public static void RestrictToOwner(Stream stream) =>
#pragma warning disable CA1416 // Never called on Windows: there is no mode reader there.
        RestrictToOwner(stream, PhysicalFileSystem.ReplaceableStatusReaderFor(OperatingSystem.IsWindows()), File.SetUnixFileMode);
#pragma warning restore CA1416

    /// <summary>As <see cref="RestrictToOwner(Stream)"/>, with the platform calls given, so a test on Windows reaches every branch.</summary>
    /// <param name="stream">The open output.</param>
    /// <param name="readRegularFileStatus">Gives a regular file's status and <see langword="null"/> otherwise; <see langword="null"/> where there are no Unix modes.</param>
    /// <param name="setMode">Sets the mode of an open file.</param>
    internal static void RestrictToOwner(Stream stream, Func<SafeFileHandle, PhysicalFileSystem.RegularFileStatus?>? readRegularFileStatus, Action<SafeFileHandle, UnixFileMode> setMode)
    {
        if (stream is not FileStream file || readRegularFileStatus?.Invoke(file.SafeFileHandle) is not { } status || (status.Mode & ~OwnerBits) == 0)
        {
            return;
        }

        try
        {
            setMode(file.SafeFileHandle, OwnerReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Another user's file, or a file system without modes: the transfer goes on.
        }
    }
}

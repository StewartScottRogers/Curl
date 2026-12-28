using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Curl.Protocol.Abstractions;

/// <summary><see cref="IPathSystemCalls" /> over the runtime's <c>libSystem.Native</c> shims.</summary>
[ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: a thin adapter over calls only Linux and macOS take raw bytes in.")]
internal sealed partial class NativePathSystemCalls : IPathSystemCalls
{
    private const int FileTypeMask = 0xF000;

    public unsafe SafeFileHandle? Open(byte[] path, int flags, int mode, out int errno)
    {
        fixed (byte* name = path)
        {
            nint descriptor = SystemNativeOpen(name, flags, mode);
            errno = descriptor < 0 ? Marshal.GetLastPInvokeError() : 0;
            return descriptor < 0 ? null : new SafeFileHandle(descriptor, ownsHandle: true);
        }
    }

    public unsafe int FileTypeOf(byte[] path, out int errno)
    {
        FileStatus status;
        fixed (byte* name = path)
        {
            bool found = SystemNativeStat(name, &status) == 0;
            errno = found ? 0 : Marshal.GetLastPInvokeError();
            return found ? status.Mode & FileTypeMask : -1;
        }
    }

    public unsafe long ModificationTimeOf(byte[] path, out int errno)
    {
        FileStatus status;
        fixed (byte* name = path)
        {
            bool found = SystemNativeStat(name, &status) == 0;
            errno = found ? 0 : Marshal.GetLastPInvokeError();
            return found ? status.ModificationTime : 0;
        }
    }

    public unsafe int Unlink(byte[] path)
    {
        fixed (byte* name = path)
        {
            return SystemNativeUnlink(name) == 0 ? 0 : Marshal.GetLastPInvokeError();
        }
    }

    public unsafe int Rename(byte[] from, byte[] to)
    {
        fixed (byte* oldName = from)
        fixed (byte* newName = to)
        {
            return SystemNativeRename(oldName, newName) == 0 ? 0 : Marshal.GetLastPInvokeError();
        }
    }

    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_Open", SetLastError = true)]
    private static unsafe partial nint SystemNativeOpen(byte* path, int flags, int mode);

    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_Stat", SetLastError = true)]
    private static unsafe partial int SystemNativeStat(byte* path, FileStatus* status);

    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_Unlink", SetLastError = true)]
    private static unsafe partial int SystemNativeUnlink(byte* path);

    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_Rename", SetLastError = true)]
    private static unsafe partial int SystemNativeRename(byte* from, byte* to);

    [StructLayout(LayoutKind.Sequential, Size = 256)]
    private struct FileStatus
    {
        public int Flags;

        public int Mode;

        public uint UserId;

        public uint GroupId;

        public long Size;

        public long AccessTime;

        public long AccessTimeNanoseconds;

        public long ModificationTime;
    }
}

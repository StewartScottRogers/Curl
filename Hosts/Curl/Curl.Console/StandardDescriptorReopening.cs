using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Curl.Console;

/// <summary>
/// curl 8.24.0's <c>main_checkfds</c> off Windows: a standard descriptor closed at start-up is opened on
/// <c>/dev/null</c>, 0 for reading and 1 and 2 for writing, before anything else can use the number (ADR-2007).
/// </summary>
/// <remarks>
/// The .NET runtime runs first and takes the free numbers for its own pipes, which are close-on-exec, as no
/// inherited descriptor is. So <c>/dev/null</c> is put on each such number and the program image is replaced by
/// itself with the same arguments: the new runtime finds 0 to 2 open and leaves them alone. The process id and
/// exit status are unchanged.
/// </remarks>
internal static partial class StandardDescriptorReopening
{
    internal const int ReadOnly = 0;

    internal const int WriteOnly = 1;

    private const int LastStandardDescriptor = 2;

    /// <summary>Restarts the program with <c>/dev/null</c> on every closed standard descriptor; returns when none is closed, and on Windows.</summary>
    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: replaces the running process, which only Linux and macOS do.")]
    internal static void ForCurrentPlatform()
    {
        if (!OperatingSystem.IsWindows() && RawCommandLineArguments.ReadForCurrentPlatform() is { } arguments && Environment.ProcessPath is { } program)
        {
            Reopen(NativeInheritedFileDescriptor.IsInherited, OpenDevNull, DuplicateOnto, Close, () => ReplaceImage(program, arguments));
        }
    }

    internal static void Reopen(
        Func<int, bool> isInherited,
        Func<int, int> openDevNull,
        Func<int, int, int> duplicateOnto,
        Func<int, int> close,
        Action replaceImage)
    {
        int[] closed = [.. Enumerable.Range(0, LastStandardDescriptor + 1).Where(descriptor => !isInherited(descriptor))];
        if (closed.Length == 0 || !closed.All(descriptor => PutDevNullOn(descriptor, openDevNull, duplicateOnto, close)))
        {
            return;
        }

        replaceImage();
    }

    private static bool PutDevNullOn(int descriptor, Func<int, int> openDevNull, Func<int, int, int> duplicateOnto, Func<int, int> close)
    {
        int opened = openDevNull(descriptor == 0 ? ReadOnly : WriteOnly);
        if (opened < 0 || opened == descriptor)
        {
            return opened == descriptor;
        }

        bool duplicated = duplicateOnto(opened, descriptor) == descriptor;
        if (opened > LastStandardDescriptor)
        {
            _ = close(opened);
        }

        return duplicated;
    }

    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: a thin adapter over Linux and macOS's open.")]
    private static unsafe int OpenDevNull(int flags)
    {
        fixed (byte* name = "/dev/null\0"u8)
        {
            return (int)Open(name, flags, 0);
        }
    }

    [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: a thin adapter over Linux and macOS's execv.")]
    private static unsafe void ReplaceImage(string program, IReadOnlyList<byte[]> arguments)
    {
        byte** argv = (byte**)NativeMemory.AllocZeroed((nuint)(arguments.Count + 1), (nuint)sizeof(byte*));
        for (int index = 0; index < arguments.Count; index++)
        {
            argv[index] = (byte*)NativeMemory.AllocZeroed((nuint)arguments[index].Length + 1);
            arguments[index].CopyTo(new Span<byte>(argv[index], arguments[index].Length));
        }

        // Returns only when it fails, and then the run goes on as it is.
        fixed (byte* path = System.Text.Encoding.UTF8.GetBytes(program + '\0'))
        {
            _ = Execute(path, argv);
        }
    }

    [LibraryImport("libSystem.Native", EntryPoint = "SystemNative_Open")]
    private static unsafe partial nint Open(byte* path, int flags, int mode);

    [LibraryImport("libc", EntryPoint = "dup2")]
    private static partial int DuplicateOnto(int descriptor, int target);

    [LibraryImport("libc", EntryPoint = "close")]
    private static partial int Close(int descriptor);

    [LibraryImport("libc", EntryPoint = "execv")]
    private static unsafe partial int Execute(byte* path, byte** arguments);
}

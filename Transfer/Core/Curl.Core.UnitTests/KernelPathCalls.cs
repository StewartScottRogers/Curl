using Curl.Protocol.Abstractions;
using Microsoft.Win32.SafeHandles;

namespace Curl.Core.UnitTests;

/// <summary>The kernel's path calls over .NET's files, noting each path opened.</summary>
internal sealed class KernelPathCalls : IPathSystemCalls
{
    public List<string> Opened { get; } = [];

    /// <summary>Gets a value indicating whether an open that must make a new file is refused, as a folder that is not writable refuses it.</summary>
    public bool RefusesNewFiles { get; init; }

    public SafeFileHandle? Open(byte[] path, int flags, int mode, out int errno)
    {
        Opened.Add(Text(path));
        if (RefusesNewFiles && (flags & 0x0040) != 0)
        {
            errno = 13;
            return null;
        }

        FileMode fileMode = (flags & 0x0080) != 0 ? FileMode.Create : (flags & 0x0020) != 0 ? FileMode.OpenOrCreate : FileMode.Open;
        errno = 0;
        return File.OpenHandle(Text(path), fileMode, (flags & 3) == 0 ? FileAccess.Read : FileAccess.ReadWrite, FileShare.ReadWrite);
    }

    public int FileTypeOf(byte[] path, out int errno)
    {
        errno = 0;
        return Directory.Exists(Text(path)) ? 0x4000 : File.Exists(Text(path)) ? 0x8000 : -1;
    }

    public long ModificationTimeOf(byte[] path, out int errno)
    {
        errno = 0;
        return new DateTimeOffset(File.GetLastWriteTimeUtc(Text(path))).ToUnixTimeSeconds();
    }

    public int Unlink(byte[] path)
    {
        File.Delete(Text(path));
        return 0;
    }

    public int Rename(byte[] from, byte[] to)
    {
        File.Move(Text(from), Text(to), overwrite: true);
        return 0;
    }

    private static string Text(byte[] path) => SurrogateEscapeUtf8.Decode(path.AsSpan(0, path.Length - 1));
}

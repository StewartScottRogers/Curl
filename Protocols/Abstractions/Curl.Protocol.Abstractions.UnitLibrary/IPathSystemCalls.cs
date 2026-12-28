using Microsoft.Win32.SafeHandles;

namespace Curl.Protocol.Abstractions;

/// <summary>Linux's and macOS's calls on a path given as NUL-terminated bytes, each answering with an <c>errno</c>.</summary>
public interface IPathSystemCalls
{
    /// <summary><c>open(2)</c>; <see langword="null" /> with <paramref name="errno" /> when it fails.</summary>
    /// <param name="path">The path, NUL-terminated.</param>
    /// <param name="flags">The open flags, as .NET's <c>SystemNative_Open</c> takes them.</param>
    /// <param name="mode">The permissions of a file it makes; the umask is taken off them.</param>
    /// <param name="errno">The failure, or 0.</param>
    SafeFileHandle? Open(byte[] path, int flags, int mode, out int errno);

    /// <summary>The type bits of <c>stat(2)</c>'s mode, following links, or -1 with <paramref name="errno" />.</summary>
    /// <param name="path">The path, NUL-terminated.</param>
    /// <param name="errno">The failure, or 0.</param>
    int FileTypeOf(byte[] path, out int errno);

    /// <summary><c>stat(2)</c>'s modification time in seconds since 1970, following links, opening nothing.</summary>
    /// <param name="path">The path, NUL-terminated.</param>
    /// <param name="errno">The failure, or 0.</param>
    long ModificationTimeOf(byte[] path, out int errno);

    /// <summary><c>unlink(2)</c>; 0, or the failure.</summary>
    /// <param name="path">The path, NUL-terminated.</param>
    int Unlink(byte[] path);

    /// <summary><c>rename(2)</c>; 0, or the failure.</summary>
    /// <param name="from">The path, NUL-terminated.</param>
    /// <param name="to">The new path, NUL-terminated.</param>
    int Rename(byte[] from, byte[] to);
}

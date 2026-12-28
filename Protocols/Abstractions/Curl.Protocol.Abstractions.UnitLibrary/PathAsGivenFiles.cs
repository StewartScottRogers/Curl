using System.Text;
using Curl.Protocol.Abstractions;
using Microsoft.Win32.SafeHandles;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// The files a user's path names, as curl reaches them: the path goes to the operating system as given (ADR-2007).
/// </summary>
/// <remarks>
/// .NET's file APIs resolve <c>..</c> by text before they open, so after a symlinked directory they reach another
/// file than the kernel does (STD-633), and they write a byte that is not UTF-8 as U+FFFD (STD-631). Off Windows a
/// path that has a <c>..</c> segment or holds such a byte (<see cref="RawBytePath" />) is therefore passed to the
/// operating system as its bytes. Every other path, and every path on Windows, goes through .NET.
/// </remarks>
/// <param name="passesToKernel">Whether such paths are passed as bytes: off Windows.</param>
/// <param name="calls">The operating system's calls that take them.</param>
public sealed class PathAsGivenFiles(bool passesToKernel, IPathSystemCalls calls)
{
    private const int ReadOnly = 0x0000;
    private const int WriteOnly = 0x0001;
    private const int ReadWrite = 0x0002;
    private const int CloseOnExec = 0x0010;
    private const int Create = 0x0020;
    private const int Exclusive = 0x0040;
    private const int Truncate = 0x0080;

    private const int DirectoryType = 0x4000;

    private const int OperationNotPermitted = 1;
    private const int NoSuchEntry = 2;
    private const int PermissionDenied = 13;
    private const int NotADirectory = 20;
    private const int NameTooLongOnLinux = 36;
    private const int LoopOnLinux = 40;
    private const int LoopOnMacOs = 62;
    private const int NameTooLongOnMacOs = 63;

    private static readonly Dictionary<int, string> Reasons = new()
    {
        [NotADirectory] = "Not a directory",
        [LoopOnLinux] = "Too many levels of symbolic links",
        [LoopOnMacOs] = "Too many levels of symbolic links",
    };

    private const UnixFileMode ReadWriteByAll =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    /// <summary>The running platform's.</summary>
    public static PathAsGivenFiles ForProcess { get; } = new(!OperatingSystem.IsWindows(), new NativePathSystemCalls());

    /// <summary>Whether <paramref name="path" /> must go to the operating system as its bytes.</summary>
    /// <param name="path">The path.</param>
    public bool NeedsKernel(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return passesToKernel
            && (path.AsSpan().IndexOfAnyInRange('\uDC80', '\uDCFF') >= 0 || path.Split('/').Contains(".."));
    }

    /// <summary>Opens <paramref name="path" />, failing with the exceptions <see cref="FileStream" /> fails with.</summary>
    /// <param name="path">The path.</param>
    /// <param name="mode">Whether to create, truncate or append.</param>
    /// <param name="access">Read, write or both.</param>
    /// <param name="createMode">The permissions of a file it makes; 0666 when not given.</param>
    /// <param name="bufferSize">The stream's buffer; 0 or 1 makes none, so each write reaches the file at once.</param>
    public FileStream Open(string path, FileMode mode, FileAccess access, UnixFileMode? createMode = null, int bufferSize = 4096)
    {
        if (!NeedsKernel(path))
        {
            return new FileStream(path, mode, access, mode == FileMode.Open ? FileShare.Read : FileShare.ReadWrite, bufferSize);
        }

        byte[] name = NameOf(path);
        if (calls.FileTypeOf(name, out _) == DirectoryType)
        {
            throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
        }

        SafeFileHandle handle = calls.Open(name, FlagsFor(mode, access), (int)(createMode ?? ReadWriteByAll), out int errno)
            ?? throw FailureFor(errno, path);
        FileStream stream = new(handle, access, Math.Max(1, bufferSize)); // A handle's stream takes no 0; 1 is no buffer.
        if (mode == FileMode.Append)
        {
            stream.Seek(0, SeekOrigin.End);
        }

        return stream;
    }

    /// <summary>
    /// When the file was last written, to the second, from <c>stat(2)</c> on the path's bytes: nothing is opened, so
    /// a directory, a FIFO and a file the user may not read all answer. Only for a path that <see cref="NeedsKernel" />.
    /// </summary>
    /// <param name="path">The path.</param>
    public DateTime LastWriteTimeUtcByStat(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        long seconds = calls.ModificationTimeOf(NameOf(path), out int errno);
        return errno == 0 ? DateTime.UnixEpoch.AddSeconds(seconds) : throw FailureFor(errno, path);
    }

    /// <summary>Opens <paramref name="path" /> for reading.</summary>
    /// <param name="path">The path.</param>
    public FileStream OpenRead(string path) => NeedsKernel(path) ? Open(path, FileMode.Open, FileAccess.Read) : File.OpenRead(path);

    /// <summary>Every byte of the file.</summary>
    /// <param name="path">The path.</param>
    public byte[] ReadAllBytes(string path)
    {
        if (!NeedsKernel(path))
        {
            return File.ReadAllBytes(path);
        }

        using FileStream file = OpenRead(path);
        using MemoryStream contents = new();
        file.CopyTo(contents);
        return contents.ToArray();
    }

    /// <summary>The file's text, its byte order mark saying the encoding, else UTF-8.</summary>
    /// <param name="path">The path.</param>
    public string ReadAllText(string path)
    {
        if (!NeedsKernel(path))
        {
            return File.ReadAllText(path);
        }

        using StreamReader reader = new(OpenRead(path), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>The file's lines.</summary>
    /// <param name="path">The path.</param>
    public string[] ReadAllLines(string path)
    {
        using StreamReader reader = new(OpenRead(path), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        List<string> lines = [];
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return [.. lines];
    }

    /// <summary>Replaces the file's content with <paramref name="text" /> in UTF-8.</summary>
    /// <param name="path">The path.</param>
    /// <param name="text">The text.</param>
    public void WriteAllText(string path, string text)
    {
        if (NeedsKernel(path))
        {
            Write(path, FileMode.Create, text);
        }
        else
        {
            File.WriteAllText(path, text);
        }
    }

    /// <summary>Appends <paramref name="text" /> in UTF-8, making the file when there is none.</summary>
    /// <param name="path">The path.</param>
    /// <param name="text">The text.</param>
    public void AppendAllText(string path, string text)
    {
        if (NeedsKernel(path))
        {
            Write(path, FileMode.Append, text);
        }
        else
        {
            File.AppendAllText(path, text);
        }
    }

    /// <summary>The file's length in bytes.</summary>
    /// <param name="path">The path.</param>
    public long LengthOf(string path)
    {
        if (!NeedsKernel(path))
        {
            return new FileInfo(path).Length;
        }

        using FileStream file = OpenRead(path);
        return file.Length;
    }

    /// <summary>Whether something that is not a directory is there.</summary>
    /// <param name="path">The path.</param>
    public bool FileExists(string path) =>
        NeedsKernel(path) ? calls.FileTypeOf(NameOf(path), out _) is >= 0 and not DirectoryType : File.Exists(path);

    /// <summary>Whether a directory is there.</summary>
    /// <param name="path">The path.</param>
    public bool DirectoryExists(string path) =>
        NeedsKernel(path) ? calls.FileTypeOf(NameOf(path), out _) == DirectoryType : Directory.Exists(path);

    /// <summary>Removes the file.</summary>
    /// <param name="path">The path.</param>
    public void Delete(string path)
    {
        if (!NeedsKernel(path))
        {
            File.Delete(path);
            return;
        }

        int errno = calls.Unlink(NameOf(path));
        if (errno is not (0 or NoSuchEntry))
        {
            throw FailureFor(errno, path);
        }
    }

    /// <summary>Renames <paramref name="from" /> to <paramref name="to" />, over a file already there.</summary>
    /// <param name="from">The file.</param>
    /// <param name="to">Its new path.</param>
    public void Move(string from, string to)
    {
        if (!NeedsKernel(from) && !NeedsKernel(to))
        {
            File.Move(from, to, overwrite: true);
            return;
        }

        int errno = calls.Rename(NameOf(from), NameOf(to));
        if (errno != 0)
        {
            throw FailureFor(errno, to);
        }
    }

    private static byte[] NameOf(string path) => [.. RawBytePath.ToBytes(path), 0];

    private static int FlagsFor(FileMode mode, FileAccess access)
    {
        int accessFlags = access switch
        {
            FileAccess.Read => ReadOnly,
            FileAccess.Write => WriteOnly,
            _ => ReadWrite,
        };
        int modeFlags = mode switch
        {
            FileMode.Create => Create | Truncate,
            FileMode.CreateNew => Create | Exclusive,
            FileMode.Truncate => Truncate,
            FileMode.Open => 0,
            _ => Create,
        };
        return accessFlags | modeFlags | CloseOnExec;
    }

    private static Exception FailureFor(int errno, string path) => errno switch
    {
        NoSuchEntry => new FileNotFoundException($"Could not find file '{path}'.", path),
        PermissionDenied or OperationNotPermitted => new UnauthorizedAccessException($"Access to the path '{path}' is denied."),
        _ => NameFailureFor(errno, path),
    };

    private static Exception NameFailureFor(int errno, string path) =>
        errno is NameTooLongOnLinux or NameTooLongOnMacOs
            ? new PathTooLongException($"The path '{path}' is too long.")
            : OtherFailureFor(errno, path);

    // An IOException carries the errno as its HResult, as FileStream's does off Windows: FileOpenFailure reads it.
    private static IOException OtherFailureFor(int errno, string path) =>
        new(Reasons.TryGetValue(errno, out string? reason) ? $"{reason} : '{path}'" : $"The file '{path}' cannot be used (errno {errno}).", errno);

    private void Write(string path, FileMode mode, string text)
    {
        using FileStream file = Open(path, mode, FileAccess.Write);
        file.Write(Encoding.UTF8.GetBytes(text));
    }
}

namespace Curl.Extension.Abstractions.Programs;

/// <summary>
/// Finds the program an extension starts by name in the absolute directories of <c>PATH</c> and nowhere else (ADR-2052).
/// <see cref="System.Diagnostics.Process" /> given a bare name looks in Curl's own directory and the current directory
/// before <c>PATH</c>, so a file planted in the folder Curl runs in would run instead of the program meant.
/// </summary>
/// <param name="path">The <c>PATH</c> variable, or <see langword="null" /> when it is not set.</param>
/// <param name="isWindows">Whether <c>PATH</c> is <c>;</c>-separated and paths are Windows'.</param>
/// <param name="isProgramFile">Whether a path is a file the system can start.</param>
public sealed class ProgramPathSearch(string? path, bool isWindows, Func<string, bool> isProgramFile)
{
    private readonly string[] directories = AbsoluteDirectoriesOf(path, isWindows);

    /// <summary>Creates the search of this process's own <c>PATH</c> on the real file system.</summary>
    /// <returns>The search.</returns>
    public static ProgramPathSearch OfThisProcess() =>
        new(Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsWindows(), ProgramFile.IsStartable);

    /// <summary>
    /// Gives the directories of <paramref name="path" /> in order, without its empty and relative entries: both name the
    /// current directory or one under it.
    /// </summary>
    /// <param name="path">The <c>PATH</c> variable, or <see langword="null" /> when it is not set.</param>
    /// <param name="isWindows">Whether the entries are <c>;</c>-separated Windows paths, which may be double-quoted.</param>
    /// <returns>The absolute directories.</returns>
    public static string[] AbsoluteDirectoriesOf(string? path, bool isWindows) =>
        [.. (path ?? string.Empty)
            .Split(isWindows ? ';' : ':', StringSplitOptions.TrimEntries)
            .Select(entry => isWindows ? entry.Trim('"') : entry)
            .Where(entry => IsAbsolute(entry, isWindows))];

    /// <summary>
    /// Gives the path to start <paramref name="program" /> from: a path from the root as it is, and a name from the first
    /// <c>PATH</c> directory that holds it. On Windows a name without an extension is that of an <c>.exe</c>.
    /// </summary>
    /// <param name="program">The program's name or path.</param>
    /// <returns>The path, or <see langword="null" /> when no <c>PATH</c> directory holds the name, or it is a relative path.</returns>
    public string? Find(string program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (IsFromRoot(program))
        {
            return program;
        }

        return program.AsSpan().IndexOfAny(isWindows ? "/\\:" : "/") >= 0
            ? null
            : directories.Select(directory => PathIn(directory, FileNameOf(program))).FirstOrDefault(isProgramFile);
    }

    private static bool IsAbsolute(string path, bool isWindows) =>
        isWindows ? IsDriveRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal) : path.StartsWith('/');

    private static bool IsDriveRooted(string path) =>
        path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/';

    // On Windows a path such as /servers/x.exe starts at the current drive's root, which is not the current directory.
    private bool IsFromRoot(string program) =>
        program.StartsWith('/') || (isWindows && (program.StartsWith('\\') || IsDriveRooted(program)));

    // CreateProcess adds .exe to a name without an extension, so the name of a program installed as node.exe is node.
    private string FileNameOf(string program) => isWindows && !Path.HasExtension(program) ? program + ".exe" : program;

    private string PathIn(string directory, string program)
    {
        char separator = isWindows ? '\\' : '/';
        return directory.EndsWith('/') || directory.EndsWith(separator) ? directory + program : directory + separator + program;
    }
}

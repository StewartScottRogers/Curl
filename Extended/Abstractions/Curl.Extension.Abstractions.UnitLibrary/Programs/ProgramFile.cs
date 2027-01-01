using System.Diagnostics.CodeAnalysis;

namespace Curl.Extension.Abstractions.Programs;

/// <summary>Tells on the real file system whether a path is a file the system can start.</summary>
internal static class ProgramFile
{
    private const UnixFileMode AnyExecute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    /// <summary>Gives whether <paramref name="path" /> is a file and, off Windows, has an execute permission, as a shell asks.</summary>
    /// <param name="path">The path.</param>
    /// <returns>Whether the system can start it.</returns>
    // Excluded per ADR-0083: one branch runs on Windows and the other elsewhere, so no one platform reaches both.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin file system adapter with one branch per platform.")]
    internal static bool IsStartable(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        return OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & AnyExecute) != 0;
    }
}

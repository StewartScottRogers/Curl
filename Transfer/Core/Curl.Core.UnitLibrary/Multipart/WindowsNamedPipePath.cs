namespace Curl.Core.Multipart;

/// <summary>Tells a path that names a local Windows named pipe from any other.</summary>
public static class WindowsNamedPipePath
{
    private const string PipeDirectory = @"\\.\pipe\";

    private const string VerbatimPipeDirectory = @"\\?\pipe\";

    /// <summary>The platform curl's rule: <see cref="IsLocalPipe" /> on Windows, no path elsewhere.</summary>
    /// <param name="runsOnWindows">Whether the process runs on Windows.</param>
    /// <returns>Which paths are opened as curl opens a Windows named pipe.</returns>
    public static Func<string, bool> ForPlatform(bool runsOnWindows) => runsOnWindows ? IsLocalPipe : static _ => false;

    /// <summary>Whether <paramref name="path" /> is <c>\\.\pipe\name</c> or <c>\\?\pipe\name</c>, with either slash.</summary>
    /// <param name="path">The path a <c>-F</c> part names.</param>
    /// <returns><see langword="true" /> when the path names a local pipe.</returns>
    public static bool IsLocalPipe(string path)
    {
        string normal = path.Replace('/', '\\');
        return normal.Length > PipeDirectory.Length
            && (normal.StartsWith(PipeDirectory, StringComparison.OrdinalIgnoreCase)
                || normal.StartsWith(VerbatimPipeDirectory, StringComparison.OrdinalIgnoreCase));
    }
}

namespace Curl.Cli;

/// <summary>
/// Tells whether a path names the Windows null device to curl's <c>stat</c>, which .NET's file APIs do not see.
/// </summary>
/// <remarks>
/// Measured with curl 8.24.0 on Windows (BL-7045, STD-561): <c>NUL</c> in any case, with any run of
/// trailing colons, dots and spaces, alone or after a folder that exists, and <c>\\.\NUL</c> or
/// <c>\\?\NUL</c> with either slash. <c>nul.txt</c> and <c>nosuch\NUL</c> are not found.
/// </remarks>
public static class WindowsNullDevice
{
    /// <summary>Reports whether <paramref name="path"/> names the null device on Windows.</summary>
    /// <param name="path">The path as typed.</param>
    /// <param name="directoryExists">Tells whether the folder before the name exists.</param>
    /// <returns><see langword="true" /> when it does.</returns>
    public static bool IsNamedBy(string path, Func<string, bool> directoryExists)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(directoryExists);
        if (path.Replace('/', '\\').ToUpperInvariant() is @"\\.\NUL" or @"\\?\NUL")
        {
            return true;
        }

        int nameStart = path.LastIndexOfAny(['\\', '/']) + 1;
        return path.AsSpan(nameStart).TrimEnd(" .:").Equals("nul", StringComparison.OrdinalIgnoreCase)
            && (nameStart == 0 || directoryExists(path[..nameStart]));
    }
}

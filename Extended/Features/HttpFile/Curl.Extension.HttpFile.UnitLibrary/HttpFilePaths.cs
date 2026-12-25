namespace Curl.Extension.HttpFile;

/// <summary>Where a file that a .http file refers to is: relative paths start at the .http file's folder.</summary>
internal static class HttpFilePaths
{
    /// <summary>Gives <paramref name="path" /> as seen from the folder of the .http file at <paramref name="httpFilePath" />.</summary>
    /// <param name="httpFilePath">The .http file's path, as given.</param>
    /// <param name="path">A path written in, or beside, the .http file.</param>
    /// <returns><paramref name="path" /> itself when it is rooted, else the directory part of <paramref name="httpFilePath" />, as written, then <paramref name="path" />.</returns>
    public static string Beside(string httpFilePath, string path)
    {
        if (Path.IsPathRooted(path))
        {
            return path;
        }

        int separator = Math.Max(httpFilePath.LastIndexOf('/'), httpFilePath.LastIndexOf('\\'));
        return httpFilePath[..(separator + 1)] + path;
    }
}

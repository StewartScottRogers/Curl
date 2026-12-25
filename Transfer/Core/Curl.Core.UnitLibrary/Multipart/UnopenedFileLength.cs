namespace Curl.Core.Multipart;

/// <summary>
/// The length <c>stat</c> gives a <c>-F</c> file that did not open: one the process may not read, or one another
/// process has locked. curl sizes each form file before it opens it, so such a file's size is in the
/// <c>Content-Length</c> and only the read at send time fails (measured with curl 8.24.0, BL-7043).
/// </summary>
internal static class UnopenedFileLength
{
    /// <summary>Gives the size of the file at <paramref name="path" />, asking the disk without opening it.</summary>
    /// <param name="path">The path the part names.</param>
    /// <returns>The size in bytes, or <see langword="null" /> when the path names no file.</returns>
    internal static long? OfExistingFile(string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        FileInfo file = new(path);
        return file.Exists ? file.Length : null;
    }
}

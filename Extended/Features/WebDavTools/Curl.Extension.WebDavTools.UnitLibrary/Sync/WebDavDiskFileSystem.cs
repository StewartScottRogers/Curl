namespace Curl.Extension.WebDavTools.Sync;

/// <summary>The <see cref="IWebDavLocalFileSystem"/> that reads the real disk.</summary>
/// <param name="namesIgnoreCase">Whether the disk holds one file for two names differing only by case.</param>
public sealed class WebDavDiskFileSystem(bool namesIgnoreCase) : IWebDavLocalFileSystem
{
    /// <summary>
    /// Creates the file system of the current platform: Windows and macOS format their disks to ignore case by default,
    /// Linux does not (ADR-1746).
    /// </summary>
    public WebDavDiskFileSystem()
        : this(!OperatingSystem.IsLinux())
    {
    }

    /// <inheritdoc/>
    public bool NamesIgnoreCase => namesIgnoreCase;

    /// <inheritdoc/>
    public WebDavLocalFile? FindFile(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? new WebDavLocalFile(file.Length, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero)) : null;
    }
}

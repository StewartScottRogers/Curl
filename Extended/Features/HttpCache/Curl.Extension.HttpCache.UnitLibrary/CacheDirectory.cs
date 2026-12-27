using System.Runtime.Versioning;

namespace Curl.Extension.HttpCache;

/// <summary>
/// A directory of cache entry files, one stored response each, named by its <see cref="CacheKey"/>
/// with the extension <c>.entry</c>. A write goes to a temporary file first and replaces the entry
/// in one move, so a reader sees the old entry or the new one, never half of one.
/// </summary>
/// <remarks>
/// Entries can hold responses to authenticated requests (ADR-1541), so where the operating system has Unix
/// permissions the directory is created owner-only (<c>0700</c>) and each entry file owner-only (<c>0600</c>),
/// as the OAuth2 token cache is (EXT-193, ADR-1594). On Windows both inherit the profile's access control list.
/// </remarks>
public sealed class CacheDirectory
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode OwnerReadWriteSearch = OwnerReadWrite | UnixFileMode.UserExecute;

    private readonly string _path;

    [UnsupportedOSPlatformGuard("windows")]
    private readonly bool _setsOwnerOnlyModes;

    private readonly Func<string, UnixFileMode, DirectoryInfo> _createOwnerOnlyDirectory;

    /// <summary>Initializes a new instance of the <see cref="CacheDirectory"/> class.</summary>
    /// <param name="path">The directory; created on the first write.</param>
    /// <exception cref="ArgumentException">The path cannot name a directory on this platform; the message names <c>--cache-dir</c> and the path and carries no operating system text (ADR-1289).</exception>
    public CacheDirectory(string path)
        : this(path, !OperatingSystem.IsWindows())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CacheDirectory"/> class.</summary>
    /// <param name="path">The directory; created on the first write.</param>
    /// <param name="setsOwnerOnlyModes">
    /// Whether the directory and the entry files are created with owner-only Unix modes, which throws on Windows.
    /// </param>
    /// <param name="createOwnerOnlyDirectory">Creates a directory with the given Unix mode; the operating system's own call when <see langword="null"/>. A test injects it to take the owner-only branch on Windows, where the real call throws.</param>
    internal CacheDirectory(string path, bool setsOwnerOnlyModes, Func<string, UnixFileMode, DirectoryInfo>? createOwnerOnlyDirectory = null)
    {
        _path = Validated(path);
        _setsOwnerOnlyModes = setsOwnerOnlyModes;
#pragma warning disable CA1416 // Only called when _setsOwnerOnlyModes is true, which is never on Windows.
        _createOwnerOnlyDirectory = createOwnerOnlyDirectory ?? Directory.CreateDirectory;
#pragma warning restore CA1416
    }

    /// <summary>Writes <paramref name="response"/> as the entry for <paramref name="key"/>, replacing any entry it had.</summary>
    public async Task WriteAsync(string key, StoredResponse response, CancellationToken cancellationToken)
    {
        CreateTheDirectory();
        var entryPath = EntryPath(key);
        var temporaryPath = entryPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await using (var stream = new FileStream(temporaryPath, EntryCreateOptions()))
        {
            await stream.WriteAsync(StoredResponseEncoding.Encode(response), cancellationToken);
        }

        Replace(temporaryPath, entryPath);
    }

    // Windows refuses the move while another transfer holds the entry; the temporary file is not left behind (EXT-317).
    private static void Replace(string temporaryPath, string entryPath)
    {
        try
        {
            File.Move(temporaryPath, entryPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private void CreateTheDirectory()
    {
        if (_setsOwnerOnlyModes)
        {
            _createOwnerOnlyDirectory(_path, OwnerReadWriteSearch);
        }
        else
        {
            Directory.CreateDirectory(_path);
        }
    }

    /// <summary>The options an entry's temporary file is created with: owner-only (<c>0600</c>) when the modes are set.</summary>
    internal FileStreamOptions EntryCreateOptions() =>
        _setsOwnerOnlyModes ? OwnerOnlyEntryCreateOptions() : new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };

    [UnsupportedOSPlatform("windows")]
    private static FileStreamOptions OwnerOnlyEntryCreateOptions() =>
        new() { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = OwnerReadWrite };

    /// <summary>Reads the entry for <paramref name="key"/>; <see langword="null"/> when there is none, it cannot be read, or it is corrupt or truncated.</summary>
    public async Task<StoredResponse?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(EntryPath(key), cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // No such entry, or another transfer is replacing it: a miss (EXT-317).
            return null;
        }

        return StoredResponseEncoding.Decode(bytes);
    }

    /// <summary>Deletes every entry whose key starts with <paramref name="keyPrefix"/>: the entry of one request and the entries stored for it under other credentials (RFC 9111 §4.4).</summary>
    /// <param name="keyPrefix">The <see cref="CacheKey.UriPrefix"/> of the target URI.</param>
    public void RemoveEntries(string keyPrefix)
    {
        if (!Directory.Exists(_path))
        {
            return;
        }

        foreach (var entry in Directory.EnumerateFiles(_path, keyPrefix + "*.entry"))
        {
            File.Delete(entry);
        }
    }

    private static string Validated(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var names = full[Path.GetPathRoot(full.AsSpan()).Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (names.All(name => name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0) && !IsOrLiesUnderAFile(full))
            {
                return path;
            }
        }
        catch (SystemException)
        {
            // Reported below as the same refusal.
        }

        throw new ArgumentException($"--cache-dir cannot use '{path}'");
    }

    private static bool IsOrLiesUnderAFile(string fullPath)
    {
        for (var current = fullPath; current is not null; current = Path.GetDirectoryName(current))
        {
            if (File.Exists(current))
            {
                return true;
            }
        }

        return false;
    }

    private string EntryPath(string key) => Path.Combine(_path, key + ".entry");
}

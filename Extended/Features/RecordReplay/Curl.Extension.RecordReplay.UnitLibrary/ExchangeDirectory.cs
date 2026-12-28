using System.Runtime.Versioning;

namespace Curl.Extension.RecordReplay;

/// <summary>
/// A directory of exchange files (ADR-1135 section 1), one per request, named <c>&lt;key&gt;.exchange</c> by its
/// <see cref="ExchangeKey" />. A write goes to a temporary file first and replaces the file in one move, so a
/// reader sees the old exchange or the new one, never half of one.
/// </summary>
/// <remarks>
/// Exchanges hold cookies and API keys, so where the operating system has Unix permissions the directory is created
/// owner-only (<c>0700</c>) and each exchange file owner-only (<c>0600</c>), as the HTTP cache directory is (EXT-206).
/// On Windows both inherit the profile's access control list.
/// </remarks>
public class ExchangeDirectory
{
    private static readonly Lock Moving = new();

    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode OwnerReadWriteSearch = OwnerReadWrite | UnixFileMode.UserExecute;

    [UnsupportedOSPlatformGuard("windows")]
    private readonly bool _setsOwnerOnlyModes;

    private readonly Func<string, UnixFileMode, DirectoryInfo> _createOwnerOnlyDirectory;

    /// <summary>Initializes a new instance of the <see cref="ExchangeDirectory"/> class.</summary>
    /// <param name="path">The directory; created on the first write.</param>
    public ExchangeDirectory(string path)
        : this(path, !OperatingSystem.IsWindows())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ExchangeDirectory"/> class.</summary>
    /// <param name="path">The directory; created on the first write.</param>
    /// <param name="setsOwnerOnlyModes">Whether the directory and the exchange files are created with owner-only Unix modes, which throws on Windows.</param>
    /// <param name="createOwnerOnlyDirectory">Creates a directory with the given Unix mode; the operating system's own call when <see langword="null"/>. A test injects it to take the owner-only branch on Windows.</param>
    internal ExchangeDirectory(string path, bool setsOwnerOnlyModes, Func<string, UnixFileMode, DirectoryInfo>? createOwnerOnlyDirectory = null)
    {
        Path = path;
        _setsOwnerOnlyModes = setsOwnerOnlyModes;
#pragma warning disable CA1416 // Only called when _setsOwnerOnlyModes is true, which is never on Windows.
        _createOwnerOnlyDirectory = createOwnerOnlyDirectory ?? Directory.CreateDirectory;
#pragma warning restore CA1416
    }
    /// <summary>Gets the directory's path, as the option gave it.</summary>
    public string Path { get; }

    /// <summary>Writes <paramref name="exchange" /> as the file for <paramref name="key" />, replacing any it had.</summary>
    public virtual async Task WriteAsync(string key, RecordedExchange exchange, CancellationToken cancellationToken)
    {
        CreateTheDirectory();
        var filePath = FilePath(key);
        var temporaryPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await using (var stream = new FileStream(temporaryPath, ExchangeCreateOptions()))
        {
            await stream.WriteAsync(RecordedExchangeEncoding.Encode(exchange), cancellationToken);
        }

        Replace(temporaryPath, filePath);
    }

    // Two -Z transfers of one URL record it at once, and Windows refuses a move onto a file another move holds, so
    // the moves take turns (EXT-306). No temporary file is left when one fails.
    private static void Replace(string temporaryPath, string filePath)
    {
        lock (Moving)
        {
            try
            {
                File.Move(temporaryPath, filePath, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private void CreateTheDirectory()
    {
        if (_setsOwnerOnlyModes)
        {
            _createOwnerOnlyDirectory(Path, OwnerReadWriteSearch);
        }
        else
        {
            Directory.CreateDirectory(Path);
        }
    }

    /// <summary>The options an exchange's temporary file is created with: owner-only (<c>0600</c>) when the modes are set.</summary>
    internal FileStreamOptions ExchangeCreateOptions() =>
        _setsOwnerOnlyModes ? OwnerOnlyExchangeCreateOptions() : new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };

    [UnsupportedOSPlatform("windows")]
    private static FileStreamOptions OwnerOnlyExchangeCreateOptions() =>
        new() { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = OwnerReadWrite };

    /// <summary>Reads the file for <paramref name="key" />; <see langword="null" /> when there is none or it is not an exchange file.</summary>
    public async Task<RecordedExchange?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(FilePath(key), cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        return RecordedExchangeEncoding.Decode(bytes);
    }

    private string FilePath(string key) => System.IO.Path.Combine(Path, key + ".exchange");
}

using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.CompressionDictionary;

/// <summary>
/// Keeps dictionaries in a directory, two files each named by the dictionary's SHA-256 in hex:
/// <c>&lt;hash&gt;.dictionary</c> holds its bytes and <c>&lt;hash&gt;.metadata</c> its <see cref="StoredDictionary"/>.
/// Picks the dictionary to advertise for a request by RFC 9842 section 2.2.2.
/// </summary>
/// <remarks>
/// A dictionary is a stored response body, which may be private, so where the operating system has Unix permissions
/// the directory is created owner-only (<c>0700</c>) and each file is owner-only (<c>0600</c>), as the
/// <c>--cache-dir</c> directory is (EXT-255, ADR-1706). Each file is written to a temporary file that replaces it.
/// </remarks>
public sealed class DictionaryStore
{
    private const string ContentExtension = ".dictionary";
    private const string MetadataExtension = ".metadata";
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerReadWriteSearch = OwnerReadWrite | UnixFileMode.UserExecute;

    private readonly string directory;
    private readonly TimeProvider timeProvider;

    [UnsupportedOSPlatformGuard("windows")]
    private readonly bool setsOwnerOnlyModes;

    private readonly Func<string, UnixFileMode, DirectoryInfo> createOwnerOnlyDirectory;

    /// <summary>Initializes a new instance of the <see cref="DictionaryStore"/> class.</summary>
    /// <param name="directory">The directory; created on the first store.</param>
    /// <param name="timeProvider">The clock a dictionary's fetch time is read from.</param>
    public DictionaryStore(string directory, TimeProvider timeProvider)
        : this(directory, timeProvider, !OperatingSystem.IsWindows())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DictionaryStore"/> class.</summary>
    /// <param name="directory">The directory; created on the first store.</param>
    /// <param name="timeProvider">The clock a dictionary's fetch time is read from.</param>
    /// <param name="setsOwnerOnlyModes">Whether the directory and files are created with owner-only Unix modes, which throws on Windows.</param>
    /// <param name="createOwnerOnlyDirectory">Creates a directory with the given Unix mode; the operating system's own call when <see langword="null"/>. A test injects it to take the owner-only branch on Windows.</param>
    internal DictionaryStore(string directory, TimeProvider timeProvider, bool setsOwnerOnlyModes, Func<string, UnixFileMode, DirectoryInfo>? createOwnerOnlyDirectory = null)
    {
        this.directory = directory;
        this.timeProvider = timeProvider;
        this.setsOwnerOnlyModes = setsOwnerOnlyModes;
#pragma warning disable CA1416 // Only called when setsOwnerOnlyModes is true, which is never on Windows.
        this.createOwnerOnlyDirectory = createOwnerOnlyDirectory ?? Directory.CreateDirectory;
#pragma warning restore CA1416
    }

    /// <summary>
    /// Stores <paramref name="content"/>, fetched from <paramref name="dictionaryUrl"/> with
    /// <paramref name="directives"/>, replacing any dictionary with the same hash.
    /// </summary>
    public async Task<StoredDictionary> StoreAsync(Uri dictionaryUrl, UseAsDictionary directives, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var dictionary = new StoredDictionary(dictionaryUrl, directives, SHA256.HashData(content.Span), timeProvider.GetUtcNow());
        CreateTheDirectory();
        var path = PathOf(dictionary.Hash);
        await ReplaceFileAsync(path + ContentExtension, content, cancellationToken).ConfigureAwait(false);
        await ReplaceFileAsync(path + MetadataExtension, Encoding.UTF8.GetBytes(StoredDictionaryEncoding.Encode(dictionary)), cancellationToken).ConfigureAwait(false);
        return dictionary;
    }

    private void CreateTheDirectory()
    {
        if (setsOwnerOnlyModes)
        {
            createOwnerOnlyDirectory(directory, OwnerReadWriteSearch);
        }
        else
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>Writes a temporary file and moves it over <paramref name="path"/>, so a file that was there with a wider mode is replaced.</summary>
    private async Task ReplaceFileAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await using (var stream = new FileStream(temporaryPath, FileCreateOptions()))
        {
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    /// <summary>The options a temporary file is created with: owner-only (<c>0600</c>) when the modes are set.</summary>
    internal FileStreamOptions FileCreateOptions() =>
        setsOwnerOnlyModes ? OwnerOnlyFileCreateOptions() : new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };

    [UnsupportedOSPlatform("windows")]
    private static FileStreamOptions OwnerOnlyFileCreateOptions() =>
        new() { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = OwnerReadWrite };

    /// <summary>
    /// The dictionary to advertise for <paramref name="requestUrl"/>: of those whose pattern matches it, the one with
    /// the longest <c>match</c>, and of equally long ones the most recently fetched (RFC 9842 section 2.2.2). Curl
    /// has no request destinations, so <c>match-dest</c> takes no part. Null when none matches.
    /// </summary>
    public async Task<StoredDictionary?> FindBestMatchAsync(Uri requestUrl, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        StoredDictionary? best = null;
        foreach (var metadataPath in Directory.EnumerateFiles(directory, "*" + MetadataExtension))
        {
            var candidate = StoredDictionaryEncoding.Decode(await File.ReadAllTextAsync(metadataPath, cancellationToken).ConfigureAwait(false));
            if (candidate is not null && Matches(candidate, requestUrl) && IsBetter(candidate, best))
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>The bytes of <paramref name="dictionary"/>; null when its file is gone.</summary>
    public async Task<byte[]?> ReadContentAsync(StoredDictionary dictionary, CancellationToken cancellationToken)
    {
        var path = PathOf(dictionary.Hash) + ContentExtension;
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false) : null;
    }

    private string PathOf(byte[] hash) => Path.Combine(directory, Convert.ToHexStringLower(hash));

    private static bool Matches(StoredDictionary candidate, Uri requestUrl) =>
        DictionaryMatchPattern.Compile(candidate.Url, candidate.Directives.Match)?.Matches(requestUrl) == true;

    /// <summary>Whether <paramref name="candidate"/> wins over <paramref name="best"/>: a longer match, or as long and fetched later.</summary>
    internal static bool IsBetter(StoredDictionary candidate, StoredDictionary? best)
    {
        if (best is null)
        {
            return true;
        }

        var lengthOrder = candidate.Directives.Match.Length.CompareTo(best.Directives.Match.Length);
        return lengthOrder > 0 || (lengthOrder == 0 && candidate.FetchedAt > best.FetchedAt);
    }
}

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Pins EXT-193 (ADR-1594): where the operating system has Unix permissions, the <c>--cache-dir</c> directory is created
/// owner-only (<c>0700</c>) and each entry file owner-only (<c>0600</c>), since entries can hold responses to
/// authenticated requests; without the owner-only modes (Windows) both are created as before.
/// </summary>
[TestClass]
public sealed class FitnessExt193Tests
{
    private static readonly DateTimeOffset RequestTime = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private string _parent = string.Empty;

    public TestContext TestContext { get; set; } = null!;

    private string CacheDirectoryPath => Path.Combine(_parent, "cdk2");

    [TestInitialize]
    public void CreateParentDirectoryName() => _parent = Path.Combine(Path.GetTempPath(), "curl-ext193-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteParentDirectory()
    {
        if (Directory.Exists(_parent))
        {
            Directory.Delete(_parent, recursive: true);
        }
    }

    private static StoredResponse Sample() =>
        new("HTTP/1.1 200 OK", 200, [new("Cache-Control", "private, max-age=600")], "secret body"u8.ToArray(), RequestTime, RequestTime.AddSeconds(1));

    [TestMethod]
    public async Task WriteAsync_WithoutOwnerOnlyModes_CreatesTheDirectoryAndAReadableEntry()
    {
        var cache = new CacheDirectory(CacheDirectoryPath, setsOwnerOnlyModes: false);
        var key = CacheKey.For("GET", new Uri("https://127.0.0.1/cache/u1"));

        await cache.WriteAsync(key, Sample(), TestContext.CancellationToken);

        var read = await cache.ReadAsync(key, TestContext.CancellationToken);
        Assert.IsNotNull(read);
        CollectionAssert.AreEqual(Sample().Body, read.Body);
        CollectionAssert.AreEqual(new[] { key + ".entry" }, Directory.GetFiles(CacheDirectoryPath).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void EntryCreateOptions_WithoutOwnerOnlyModes_CreatesANewWriteOnlyFile()
    {
        var options = new CacheDirectory(CacheDirectoryPath, setsOwnerOnlyModes: false).EntryCreateOptions();

        Assert.AreEqual(FileMode.CreateNew, options.Mode);
        Assert.AreEqual(FileAccess.Write, options.Access);
        Assert.IsNull(options.UnixCreateMode);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task WriteAsync_OwnerOnlyModesOnWindows_ReachesTheUnixDirectoryMode()
    {
        var cache = new CacheDirectory(CacheDirectoryPath, setsOwnerOnlyModes: true);

        await Assert.ThrowsExactlyAsync<PlatformNotSupportedException>(
            () => cache.WriteAsync(CacheKey.For("GET", new Uri("https://127.0.0.1/cache/u1")), Sample(), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task WriteAsync_OwnerOnlyModes_CreatesTheDirectoryWithUserReadWriteSearchOnly()
    {
        string? createdPath = null;
        UnixFileMode? createdMode = null;
        var cache = new CacheDirectory(
            CacheDirectoryPath,
            setsOwnerOnlyModes: true,
            (path, mode) =>
            {
                createdPath = path;
                createdMode = mode;
                return Directory.CreateDirectory(path);
            });

        // The entry file's own owner-only mode throws on Windows, after the directory was asked for.
        await Task.Run(async () =>
        {
            try
            {
                await cache.WriteAsync(CacheKey.For("GET", new Uri("https://127.0.0.1/cache/u2")), Sample(), TestContext.CancellationToken);
            }
            catch (PlatformNotSupportedException)
            {
            }
        }, TestContext.CancellationToken);

        Assert.AreEqual(CacheDirectoryPath, createdPath);
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, createdMode);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void EntryCreateOptions_OwnerOnlyModesOnWindows_ReachesTheUnixFileMode()
    {
        var cache = new CacheDirectory(CacheDirectoryPath, setsOwnerOnlyModes: true);

        Assert.ThrowsExactly<PlatformNotSupportedException>(() => cache.EntryCreateOptions());
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task WriteAsync_OffWindows_CreatesTheDirectory0700AndEachEntry0600()
    {
        var cache = new CacheDirectory(CacheDirectoryPath);
        var basic = CacheKey.For("GET", new Uri("https://127.0.0.1/cache/u1"));
        var bearer = CacheKey.For("GET", new Uri("https://127.0.0.1/cache/private"));

        await cache.WriteAsync(basic, Sample(), TestContext.CancellationToken);
        await cache.WriteAsync(bearer, Sample(), TestContext.CancellationToken);

#pragma warning disable CA1416 // Excluded on Windows by the OSCondition above.
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(CacheDirectoryPath));
        foreach (var entry in Directory.GetFiles(CacheDirectoryPath))
        {
            Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(entry), entry);
        }
#pragma warning restore CA1416
        Assert.HasCount(2, Directory.GetFiles(CacheDirectoryPath));
    }
}

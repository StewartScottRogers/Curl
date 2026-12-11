namespace Curl.Extension.RecordReplay.UnitTests;

[TestClass]
public sealed class ExchangeDirectoryTests
{
    private string _directory = null!;

    [TestInitialize]
    public void CreatePath() => _directory = Path.Combine(Path.GetTempPath(), "recordreplay-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task WriteAsync_AnExchange_IsReadBackFromKeyDotExchange_Adr1129Section1()
    {
        var directory = new ExchangeDirectory(_directory);

        await directory.WriteAsync("abc", new RecordedExchange("GET", "http://example.com/", 200, [1], [2]), CancellationToken.None);
        var read = await directory.ReadAsync("abc", CancellationToken.None);

        Assert.AreEqual(_directory, directory.Path);
        Assert.IsTrue(File.Exists(Path.Combine(_directory, "abc.exchange")));
        Assert.AreEqual(200, read!.StatusCode);
        Assert.HasCount(1, Directory.GetFiles(_directory));
    }

    [TestMethod]
    public async Task ReadAsync_NoDirectoryNoFileOrNotAnExchange_GivesNone_Adr1129Section1()
    {
        var directory = new ExchangeDirectory(_directory);

        Assert.IsNull(await directory.ReadAsync("abc", CancellationToken.None));
        Directory.CreateDirectory(_directory);
        Assert.IsNull(await directory.ReadAsync("abc", CancellationToken.None));
        await File.WriteAllTextAsync(Path.Combine(_directory, "abc.exchange"), "not an exchange");
        Assert.IsNull(await directory.ReadAsync("abc", CancellationToken.None));
    }

    [TestMethod]
    public void ExchangeCreateOptions_WithoutOwnerOnlyModes_CreatesANewWriteOnlyFile_Ext206()
    {
        var options = new ExchangeDirectory(_directory, setsOwnerOnlyModes: false).ExchangeCreateOptions();

        Assert.AreEqual(FileMode.CreateNew, options.Mode);
        Assert.AreEqual(FileAccess.Write, options.Access);
        Assert.IsNull(options.UnixCreateMode);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ExchangeCreateOptions_OwnerOnlyModesOnWindows_ReachesTheUnixFileMode_Ext206()
    {
        var directory = new ExchangeDirectory(_directory, setsOwnerOnlyModes: true);

        Assert.ThrowsExactly<PlatformNotSupportedException>(() => directory.ExchangeCreateOptions());
    }

    [TestMethod]
    public async Task WriteAsync_OwnerOnlyModes_CreatesTheDirectoryWithUserReadWriteSearchOnly_Ext206()
    {
        string? createdPath = null;
        UnixFileMode? createdMode = null;
        var directory = new ExchangeDirectory(
            _directory,
            setsOwnerOnlyModes: true,
            (path, mode) =>
            {
                createdPath = path;
                createdMode = mode;
                return Directory.CreateDirectory(path);
            });

        // The exchange file's own owner-only mode throws on Windows, after the directory was asked for.
        try
        {
            await directory.WriteAsync("abc", new RecordedExchange("GET", "http://example.com/", 200, [1], [2]), CancellationToken.None);
        }
        catch (PlatformNotSupportedException)
        {
        }

        Assert.AreEqual(_directory, createdPath);
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, createdMode);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task WriteAsync_OffWindows_CreatesTheDirectory0700AndTheExchange0600_Ext206()
    {
        await new ExchangeDirectory(_directory).WriteAsync("abc", new RecordedExchange("GET", "http://example.com/", 200, [1], [2]), CancellationToken.None);

        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_directory));
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(_directory, "abc.exchange")));
    }
}

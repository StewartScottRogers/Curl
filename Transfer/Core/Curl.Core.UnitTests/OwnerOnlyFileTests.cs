using Curl.Core.FileSystem;
using Microsoft.Win32.SafeHandles;

namespace Curl.Core;

/// <summary>Pins <see cref="OwnerOnlyFile"/> (EXT-221, BL-6996, ADR-1705).</summary>
[TestClass]
public sealed class OwnerOnlyFileTests
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode WorldReadable = OwnerReadWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private readonly List<UnixFileMode> modesSet = [];

    private string path = string.Empty;

    [TestInitialize]
    public void CreateFile() => path = Path.GetTempFileName();

    [TestCleanup]
    public void DeleteFile() => File.Delete(path);

    [TestMethod]
    public void RestrictToOwner_RegularFileOthersCanRead_SetsOwnerReadWrite()
    {
        Restrict(_ => WorldReadable);

        CollectionAssert.AreEqual(new[] { OwnerReadWrite }, modesSet);
    }

    [TestMethod]
    [DataRow(OwnerReadWrite)]
    [DataRow(OwnerReadWrite | UnixFileMode.UserExecute)]
    public void RestrictToOwner_FileAlreadyOwnerOnly_LeavesIt(UnixFileMode mode)
    {
        Restrict(_ => mode);

        Assert.AreEqual(0, modesSet.Count);
    }

    [TestMethod]
    public void RestrictToOwner_NotARegularFile_LeavesIt()
    {
        Restrict(_ => null);

        Assert.AreEqual(0, modesSet.Count);
    }

    [TestMethod]
    public void RestrictToOwner_PlatformWithoutModes_LeavesIt()
    {
        Restrict(null);

        Assert.AreEqual(0, modesSet.Count);
    }

    [TestMethod]
    public void RestrictToOwner_NotAFileStream_LeavesIt()
    {
        using MemoryStream memory = new();

        OwnerOnlyFile.RestrictToOwner(memory, _ => StatusWith(WorldReadable), (_, mode) => modesSet.Add(mode));
        OwnerOnlyFile.RestrictToOwner(memory);

        Assert.AreEqual(0, modesSet.Count);
    }

    [TestMethod]
    [DataRow(typeof(UnauthorizedAccessException))]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(PlatformNotSupportedException))]
    public void RestrictToOwner_ModeCannotBeChanged_GoesOn(Type refusal)
    {
        using FileStream file = File.OpenWrite(path);

        OwnerOnlyFile.RestrictToOwner(file, _ => StatusWith(WorldReadable), (_, _) => throw (Exception)Activator.CreateInstance(refusal)!);

        file.WriteByte(1);
        Assert.AreEqual(1, file.Length);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void RestrictToOwner_OffWindowsOnDisk_Makes644Into600()
    {
        File.SetUnixFileMode(path, WorldReadable);

        using (FileStream file = File.OpenWrite(path))
        {
            OwnerOnlyFile.RestrictToOwner(file);
        }

        Assert.AreEqual(OwnerReadWrite, File.GetUnixFileMode(path));
    }

    private static PhysicalFileSystem.RegularFileStatus StatusWith(UnixFileMode mode) => new(mode, 1000, 1000);

    private void Restrict(Func<SafeFileHandle, UnixFileMode?>? readMode)
    {
        using FileStream file = File.OpenWrite(path);
        OwnerOnlyFile.RestrictToOwner(file, readMode is null ? null : handle => readMode(handle) is { } mode ? StatusWith(mode) : null, (_, mode) => modesSet.Add(mode));
    }
}

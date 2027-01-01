using Curl.Core.FileSystem;
using Curl.Protocol.Abstractions;
using Microsoft.Win32.SafeHandles;

namespace Curl.Core.UnitTests.FileSystem;

/// <summary>
/// Fitness finding STD-207: off Windows, a <see cref="FileWriteMode.Replace" /> open writes a
/// temporary file and renames it over the path, as libcurl's <c>Curl_fopen</c> does.
/// </summary>
[TestClass]
public sealed class PhysicalFileSystemReplaceTests
{
    private const UnixFileMode Mode0666 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    private readonly string directory = Directory.CreateTempSubdirectory("curl-replace-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(directory, recursive: true);

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceOfARegularFile_ChangesItOnlyWhenTheStreamCloses()
    {
        string path = FileHolding("jar.txt", "old");

        FileOpenResult opened = await OpenForReplaceAsync(ReplacingFileSystem(Mode0666), path);
        await using (Stream content = opened.Content!)
        {
            await content.WriteAsync("new"u8.ToArray());
            content.Write("er"u8.ToArray(), 0, 2);
            await content.FlushAsync();

            Assert.AreEqual("old", File.ReadAllText(path));
            Assert.HasCount(2, Directory.GetFiles(directory, "*"));
        }

        Assert.AreEqual("newer", File.ReadAllText(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceWhoseTemporaryFileCannotBeCreated_KeepsTheOldContent()
    {
        string folder = Directory.CreateDirectory(Path.Combine(directory, "gone-soon")).FullName;
        string moved = Path.Combine(directory, "moved");
        string path = Path.Combine(folder, "jar.txt");
        File.WriteAllText(path, "old");

        // Moving the folder away between the path's open and the temporary file's stands in for
        // a folder that refuses a new file, which a test cannot arrange on every platform.
        PhysicalFileSystem fileSystem = new(setsUnixCreateMode: false, readReplaceableStatus: handle =>
        {
            handle.Dispose();
            Directory.Move(folder, moved);
            return new(Mode0666, 1000, 1000);
        });

        FileOpenResult opened = await OpenForReplaceAsync(fileSystem, path);

        Assert.IsFalse(opened.IsOpen);
        Assert.AreEqual("old", File.ReadAllText(Path.Combine(moved, "jar.txt")));
    }

    [TestMethod]
    public async Task TryReplaceFileAsync_TemporaryFileRefused_KeepsTheContent()
    {
        // The refusal is injected: a folder's permissions do not stop root, which many containers run tests as.
        string path = FileHolding("jar.txt", "old");
        Directory.CreateDirectory(Path.Combine(directory, "sub"));
        KernelPathCalls calls = new() { RefusesNewFiles = true };
        PhysicalFileSystem fileSystem = new(setsUnixCreateMode: false, readReplaceableStatus: (SafeFileHandle _) => new(Mode0666, 1000, 1000))
        {
            PathFiles = new PathAsGivenFiles(true, calls),
        };

        bool replaced = await fileSystem.TryReplaceFileAsync(
            $"{directory.Replace('\\', '/')}/sub/../jar.txt", "new"u8.ToArray(), Mode0666, CancellationToken.None);

        Assert.IsFalse(replaced);
        Assert.AreEqual("old", File.ReadAllText(path));
        Assert.HasCount(2, calls.Opened);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task TryReplaceFileAsync_LinkToAFileOffWindows_IsReplacedAndItsTargetKeepsItsContent()
    {
        string target = FileHolding("real", "KEEP");
        string link = Path.Combine(directory, "jar.txt");
        File.CreateSymbolicLink(link, "real");

        bool replaced = await new PhysicalFileSystem().TryReplaceFileAsync(link, "b=1"u8.ToArray(), Mode0666, CancellationToken.None);

        Assert.IsTrue(replaced);
        Assert.IsNull(new FileInfo(link).LinkTarget);
        Assert.AreEqual("b=1", File.ReadAllText(link));
        Assert.AreEqual("KEEP", File.ReadAllText(target));
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceOfADeviceOrPipe_WritesItInPlace()
    {
        string path = FileHolding("pipe", "old");

        FileOpenResult opened = await OpenForReplaceAsync(ReplacingFileSystem(mode: null), path);
        await using (Stream content = opened.Content!)
        {
            Assert.IsInstanceOfType<FileStream>(content);
        }

        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceUnderAMissingDirectory_Fails()
    {
        string path = Path.Combine(directory, "missing", "jar.txt");

        FileOpenResult opened = await OpenForReplaceAsync(ReplacingFileSystem(Mode0666), path);

        Assert.AreEqual(FileAccessStatus.NotFound, opened.Status);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task OpenForWriteAsync_ReplaceWhoseTemporaryFileCannotBeCreated_Fails()
    {
        // The device namespace opens NUL and refuses any other new name beside it.
        FileOpenResult opened = await OpenForReplaceAsync(ReplacingFileSystem(Mode0666), @"\\.\NUL");

        Assert.IsFalse(opened.IsOpen);
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceWhereEveryFileIsWrittenInPlace_Truncates()
    {
        string path = FileHolding("jar.txt", "old");

        FileOpenResult opened = await OpenForReplaceAsync(new PhysicalFileSystem(setsUnixCreateMode: false), path);
        await using (Stream content = opened.Content!)
        {
            Assert.IsInstanceOfType<FileStream>(content);
        }

        Assert.AreEqual(string.Empty, File.ReadAllText(path));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow(Mode0666, DisplayName = "0666")]
    public Task TryReplaceFileAsync_FileOffWindows_KeepsItsExactModeWhateverTheUmask(UnixFileMode mode) =>
        AssertReplacingKeepsModeAsync(mode);

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)] // macOS drops set-group-ID on a file whose group the user is not in, as the temporary directory's is.
    public Task TryReplaceFileAsync_SetGroupFileOnLinux_KeepsItsSetGroupBit() =>
        AssertReplacingKeepsModeAsync(Mode0666 | UnixFileMode.SetGroup);

    private async Task AssertReplacingKeepsModeAsync(UnixFileMode mode)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string path = FileHolding("jar.txt", "old");
        File.SetUnixFileMode(path, mode & ~UnixFileMode.GroupExecute);

        bool replaced = await new PhysicalFileSystem().TryReplaceFileAsync(path, "new"u8.ToArray(), Mode0666, CancellationToken.None);

        Assert.IsTrue(replaced);
        Assert.AreEqual("new", File.ReadAllText(path));
        Assert.AreEqual(mode, File.GetUnixFileMode(path));
    }

    [TestMethod]
    [DataRow(1000u, 1000u, true, DisplayName = "same owner and group")]
    [DataRow(1000u, 2000u, false, DisplayName = "another group")]
    [DataRow(2000u, 1000u, false, DisplayName = "another owner")]
    public async Task OpenForWriteAsync_Replace_CopiesTheModeOnlyWhenOwnerAndGroupAreTheOldFiles(uint userId, uint groupId, bool copies)
    {
        List<UnixFileMode> modesSet = [];
        Queue<PhysicalFileSystem.RegularFileStatus?> statuses = new(
            [new(Mode0666, userId, groupId), new(UnixFileMode.UserRead | UnixFileMode.UserWrite, 1000, 1000)]);
        PhysicalFileSystem fileSystem = new(setsUnixCreateMode: false, readReplaceableStatus: _ => statuses.Dequeue(), setMode: (_, mode) => modesSet.Add(mode));

        FileOpenResult opened = await OpenForReplaceAsync(fileSystem, FileHolding("jar.txt", "old"));
        await opened.Content!.DisposeAsync();

        CollectionAssert.AreEqual(copies ? new[] { Mode0666 } : [], modesSet);
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceWhoseTemporaryFileCannotBeExamined_LeavesItsModeAlone()
    {
        List<UnixFileMode> modesSet = [];
        Queue<PhysicalFileSystem.RegularFileStatus?> statuses = new([new(Mode0666, 1000, 1000), null]);
        PhysicalFileSystem fileSystem = new(setsUnixCreateMode: false, readReplaceableStatus: _ => statuses.Dequeue(), setMode: (_, mode) => modesSet.Add(mode));

        FileOpenResult opened = await OpenForReplaceAsync(fileSystem, FileHolding("jar.txt", "old"));
        await opened.Content!.DisposeAsync();

        Assert.IsEmpty(modesSet);
    }

    [TestMethod]
    public async Task OpenForWriteAsync_ReplaceWhoseModeCannotBeCopied_FailsAndKeepsTheOldFileAlone()
    {
        string path = FileHolding("jar.txt", "old");
        PhysicalFileSystem fileSystem = new(
            setsUnixCreateMode: false,
            readReplaceableStatus: _ => new(Mode0666, 1000, 1000),
            setMode: (_, _) => throw new UnauthorizedAccessException());

        FileOpenResult opened = await OpenForReplaceAsync(fileSystem, path);

        Assert.AreEqual(FileAccessStatus.AccessDenied, opened.Status);
        Assert.AreEqual("old", File.ReadAllText(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
    }

    [TestMethod]
    public void ModeSetterFor_Platform_SetsModesOnlyOffWindows()
    {
        Assert.IsNull(PhysicalFileSystem.ModeSetterFor(isWindows: true));
        Assert.IsNotNull(PhysicalFileSystem.ModeSetterFor(isWindows: false));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task TryReplaceFileAsync_DanglingLinkOffWindows_IsReplacedAndItsTargetIsCreatedEmpty()
    {
        string target = Path.Combine(directory, "victim.txt");
        string link = Path.Combine(directory, "jar.txt");
        File.CreateSymbolicLink(link, "victim.txt");

        bool replaced = await new PhysicalFileSystem().TryReplaceFileAsync(link, "b=1"u8.ToArray(), Mode0666, CancellationToken.None);

        Assert.IsTrue(replaced);
        Assert.IsNull(new FileInfo(link).LinkTarget);
        Assert.AreEqual("b=1", File.ReadAllText(link));
        Assert.AreEqual(string.Empty, File.ReadAllText(target));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task OpenForWriteAsync_ReplaceOfTheNullDeviceOffWindows_WritesItInPlace()
    {
        FileOpenResult opened = await OpenForReplaceAsync(new PhysicalFileSystem(), "/dev/null");

        await using Stream content = opened.Content!;
        Assert.IsInstanceOfType<FileStream>(content);
    }

    [TestMethod]
    public void ReplaceableStatusReaderFor_Platform_ReadsStatusesOnlyOffWindows()
    {
        Assert.IsNull(PhysicalFileSystem.ReplaceableStatusReaderFor(isWindows: true));
        Assert.IsNotNull(PhysicalFileSystem.ReplaceableStatusReaderFor(isWindows: false));
    }

    [TestMethod]
    [DataRow(0x81B6, 0x1B6, DisplayName = "regular file, 0666")]
    [DataRow(0x89ED, 0x9ED, DisplayName = "regular file, set-user-ID 04755")]
    [DataRow(0x21B6, -1, DisplayName = "character device")]
    [DataRow(0x11B6, -1, DisplayName = "FIFO")]
    public void ReplaceableStatusIn_Mode_GivesTheBitsAndOwnersOfARegularFileOnly(int status, int bits)
    {
        PhysicalFileSystem.RegularFileStatus? read = PhysicalFileSystem.ReplaceableStatusIn(status, 1, 2);

        Assert.AreEqual(bits < 0 ? null : new PhysicalFileSystem.RegularFileStatus((UnixFileMode)bits, 1, 2), read);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "write fails")]
    [DataRow(true, DisplayName = "flush fails")]
    public void ReplacementFileStream_AfterAFailedWrite_DeletesTheTemporaryFileAndKeepsTheOld(bool failsOnFlush)
    {
        string path = FileHolding("jar.txt", "old");
        string temporaryPath = FileHolding("jar.tmp", "partial");
        ReplacementFileStream stream = new(new FailingStream(), temporaryPath, path);

        Assert.ThrowsExactly<IOException>(() =>
        {
            if (failsOnFlush)
            {
                stream.Flush();
            }
            else
            {
                stream.Write([1], 0, 1);
            }
        });
        stream.Dispose();

        Assert.AreEqual("old", File.ReadAllText(path));
        Assert.IsFalse(File.Exists(temporaryPath));
    }

    [TestMethod]
    public void ReplacementFileStream_ThatCannotBeRenamed_ThrowsIOExceptionAndDeletesTheTemporaryFile()
    {
        string path = Directory.CreateDirectory(Path.Combine(directory, "taken")).FullName;
        string temporaryPath = FileHolding("jar.tmp", "new");
        ReplacementFileStream stream = new(new MemoryStream(), temporaryPath, path);

        Assert.ThrowsExactly<IOException>(stream.Dispose);
        stream.Dispose();

        Assert.IsFalse(File.Exists(temporaryPath));
    }

    [TestMethod]
    public void ReplacementFileStream_IsWriteOnlyAndCannotSeek()
    {
        using ReplacementFileStream stream = new(new MemoryStream(), Path.Combine(directory, "none.tmp"), FileHolding("jar.txt", "old"));

        Assert.IsFalse(stream.CanRead);
        Assert.IsFalse(stream.CanSeek);
        Assert.IsTrue(stream.CanWrite);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Read(new byte[1], 0, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));

        // Nothing was written beside the path, so there is nothing to rename over it.
        File.WriteAllText(Path.Combine(directory, "none.tmp"), "new");
    }

    private static PhysicalFileSystem ReplacingFileSystem(UnixFileMode? mode) =>
        new(setsUnixCreateMode: false, readReplaceableStatus: (SafeFileHandle _) => mode is { } bits ? new(bits, 1000, 1000) : null);

    private static ValueTask<FileOpenResult> OpenForReplaceAsync(PhysicalFileSystem fileSystem, string path) =>
        fileSystem.OpenForWriteAsync(path, FileWriteMode.Replace, Mode0666, CancellationToken.None);

    private string FileHolding(string name, string content)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private sealed class FailingStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("There is not enough space on the disk.");

        public override void Flush() => throw new IOException("There is not enough space on the disk.");
    }
}

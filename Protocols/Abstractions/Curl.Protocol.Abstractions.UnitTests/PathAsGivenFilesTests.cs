using Microsoft.Win32.SafeHandles;

namespace Curl.Protocol.Abstractions.UnitTests;

[TestClass]
public sealed class PathAsGivenFilesTests
{
    private string directory = string.Empty;

    [TestInitialize]
    public void MakeDirectory()
    {
        directory = Directory.CreateTempSubdirectory("curl-paths-").FullName.Replace('\\', '/');
        Directory.CreateDirectory($"{directory}/sub");
    }

    [TestCleanup]
    public void RemoveDirectory() => Directory.Delete(directory, recursive: true);

    [TestMethod]
    [DataRow(true, "a/../b", true)]
    [DataRow(true, "..", true)]
    [DataRow(true, "a..b/c", false)]
    [DataRow(true, "a/b", false)]
    [DataRow(false, "a/../b", false)]
    public void NeedsKernel_OffWindows_ForDotDotAndNonUtf8Bytes_Std631_Std633(bool passesToKernel, string path, bool expected) =>
        Assert.AreEqual(expected, new PathAsGivenFiles(passesToKernel, new FakeCalls()).NeedsKernel(path));

    [TestMethod]
    public void NeedsKernel_APathHoldingANonUtf8Byte_OffWindows_Std631() =>
        Assert.IsTrue(new PathAsGivenFiles(true, new FakeCalls()).NeedsKernel("a\uDCE9b"));

    [TestMethod]
    public void WriteAppendReadAndProbe_ThroughTheKernel_PassThePathAsItsBytes_Std633()
    {
        FakeCalls calls = new();
        PathAsGivenFiles files = new(true, calls);
        string path = $"{directory}/sub/../t";

        files.WriteAllText(path, "one\n");
        files.AppendAllText(path, "two\n");

        Assert.AreEqual("one\ntwo\n", files.ReadAllText(path));
        CollectionAssert.AreEqual(new[] { "one", "two" }, files.ReadAllLines(path));
        CollectionAssert.AreEqual("one\ntwo\n"u8.ToArray(), files.ReadAllBytes(path));
        Assert.AreEqual(8, files.LengthOf(path));
        Assert.IsTrue(files.FileExists(path));
        Assert.IsFalse(files.DirectoryExists(path));
        Assert.IsTrue(files.DirectoryExists($"{directory}/sub/.."));
        Assert.IsFalse(files.FileExists($"{directory}/sub/.."));
        Assert.IsFalse(files.FileExists($"{directory}/sub/../none"));
        Assert.AreEqual(path, calls.Paths[0]);
        CollectionAssert.AreEqual(new[] { 0x0001 | 0x0020 | 0x0080 | 0x0010, 0x0001 | 0x0020 | 0x0010, 0x0010 }, calls.Flags.Take(3).ToArray());
        Assert.AreEqual(Convert.ToInt32("666", 8), calls.Modes[0]);
    }

    [TestMethod]
    [DataRow(FileMode.CreateNew, FileAccess.ReadWrite, 0x0002 | 0x0020 | 0x0040 | 0x0010)]
    [DataRow(FileMode.Truncate, FileAccess.Write, 0x0001 | 0x0080 | 0x0010)]
    public void Open_GivesTheFlagsOfItsModeAndAccess(FileMode mode, FileAccess access, int flags)
    {
        FakeCalls calls = new() { OpenErrno = 13 };

        Assert.ThrowsExactly<UnauthorizedAccessException>(() => new PathAsGivenFiles(true, calls).Open($"{directory}/sub/../t", mode, access));

        Assert.AreEqual(flags, calls.Flags.Single());
    }

    [TestMethod]
    [DataRow(2, typeof(FileNotFoundException), unchecked((int)0x80070002))]
    [DataRow(1, typeof(UnauthorizedAccessException), unchecked((int)0x80070005))]
    [DataRow(13, typeof(UnauthorizedAccessException), unchecked((int)0x80070005))]
    [DataRow(36, typeof(PathTooLongException), unchecked((int)0x800700CE))]
    [DataRow(63, typeof(PathTooLongException), unchecked((int)0x800700CE))]
    [DataRow(17, typeof(IOException), 17)]
    [DataRow(20, typeof(IOException), 20)]
    [DataRow(40, typeof(IOException), 40)]
    [DataRow(62, typeof(IOException), 62)]
    [DataRow(5, typeof(IOException), 5)]
    public void Open_WhenTheKernelRefuses_FailsAsFileStreamDoes(int errno, Type expected, int result)
    {
        PathAsGivenFiles files = new(true, new FakeCalls { OpenErrno = errno });

        Exception thrown = Assert.Throws<Exception>(() => files.OpenRead($"{directory}/sub/../t"));

        Assert.AreEqual(expected, thrown.GetType());
        Assert.AreEqual(result, thrown.HResult);
    }

    [TestMethod]
    [DataRow(20, "Not a directory : '")]
    [DataRow(40, "Too many levels of symbolic links : '")]
    [DataRow(62, "Too many levels of symbolic links : '")]
    public void Open_WhenTheKernelRefuses_NamesTheReasonBeforeThePath(int errno, string reason)
    {
        PathAsGivenFiles files = new(true, new FakeCalls { OpenErrno = errno });

        IOException thrown = Assert.ThrowsExactly<IOException>(() => files.OpenRead($"{directory}/sub/../t"));

        StringAssert.StartsWith(thrown.Message, reason);
    }

    [TestMethod]
    public void LastWriteTimeUtcByStat_AsksStatAndOpensNothing()
    {
        FakeCalls calls = new() { ModificationSeconds = 1_577_934_240 };

        DateTime written = new PathAsGivenFiles(true, calls).LastWriteTimeUtcByStat($"{directory}/sub/../t");

        Assert.AreEqual(new DateTime(2020, 1, 2, 3, 4, 0, DateTimeKind.Utc), written);
        Assert.IsEmpty(calls.Paths);
    }

    [TestMethod]
    public void LastWriteTimeUtcByStat_WhenStatRefuses_Throws()
    {
        PathAsGivenFiles files = new(true, new FakeCalls { StatErrno = 20 });

        IOException thrown = Assert.ThrowsExactly<IOException>(() => files.LastWriteTimeUtcByStat($"{directory}/sub/../t"));

        Assert.AreEqual(20, thrown.HResult);
    }

    [TestMethod]
    [DataRow("sub/../t")]
    [DataRow("t")]
    public void Open_WithNoBuffer_EachWriteReachesTheFileAtOnce(string name)
    {
        PathAsGivenFiles files = new(true, new FakeCalls());
        File.WriteAllText($"{directory}/t", string.Empty);

        using FileStream writer = files.Open($"{directory}/{name}", FileMode.Open, FileAccess.Write, bufferSize: 0);
        writer.Write("x"u8);

        Assert.AreEqual(1, new FileInfo($"{directory}/t").Length);
    }

    [TestMethod]
    public void Open_ADirectory_IsDeniedAsFileStreamDoes() =>
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => new PathAsGivenFiles(true, new FakeCalls()).OpenRead($"{directory}/sub/.."));

    [TestMethod]
    public void MoveAndDelete_ThroughTheKernel_ActOnTheNamedFiles_Std633()
    {
        PathAsGivenFiles files = new(true, new FakeCalls());
        File.WriteAllText($"{directory}/from", "x");

        files.Move($"{directory}/sub/../from", $"{directory}/to");
        files.Move($"{directory}/to", $"{directory}/sub/../last");
        files.Delete($"{directory}/sub/../last");
        files.Delete($"{directory}/sub/../last");

        Assert.IsEmpty(Directory.GetFiles(directory));
    }

    [TestMethod]
    public void MoveAndDelete_WhenTheKernelRefuses_Throw()
    {
        PathAsGivenFiles files = new(true, new FakeCalls { ChangeErrno = 13 });

        Assert.ThrowsExactly<UnauthorizedAccessException>(() => files.Move($"{directory}/sub/../a", $"{directory}/b"));
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => files.Delete($"{directory}/sub/../a"));
    }

    [TestMethod]
    public void APathNeedingNoKernelCall_GoesThroughDotNet()
    {
        FakeCalls calls = new();
        PathAsGivenFiles files = new(true, calls);
        string path = $"{directory}/t";

        files.WriteAllText(path, "one\n");
        files.AppendAllText(path, "two\n");
        using (FileStream appended = files.Open(path, FileMode.Append, FileAccess.Write))
        {
            appended.WriteByte((byte)'3');
        }

        Assert.AreEqual("one\ntwo\n3", files.ReadAllText(path));
        Assert.HasCount(3, files.ReadAllLines(path));
        Assert.HasCount(9, files.ReadAllBytes(path));
        Assert.AreEqual(9, files.LengthOf(path));
        Assert.IsTrue(files.FileExists(path));
        Assert.IsTrue(files.DirectoryExists(directory));
        using (FileStream read = files.Open(path, FileMode.Open, FileAccess.Read))
        {
            Assert.AreEqual('o', (char)read.ReadByte());
        }

        files.Move(path, $"{path}2");
        files.Delete($"{path}2");
        Assert.IsEmpty(Directory.GetFiles(directory));
        Assert.IsEmpty(calls.Paths);
    }

    /// <summary>The calls over .NET's files, which resolve the test's <c>..</c> to the same place on every platform.</summary>
    private sealed class FakeCalls : IPathSystemCalls
    {
        public List<string> Paths { get; } = [];

        public List<int> Flags { get; } = [];

        public List<int> Modes { get; } = [];

        public int OpenErrno { get; init; }

        public int ChangeErrno { get; init; }

        public long ModificationSeconds { get; init; }

        public int StatErrno { get; init; }

        public long ModificationTimeOf(byte[] path, out int errno)
        {
            errno = StatErrno;
            return ModificationSeconds;
        }

        public SafeFileHandle? Open(byte[] path, int flags, int mode, out int errno)
        {
            Paths.Add(Text(path));
            Flags.Add(flags);
            Modes.Add(mode);
            errno = OpenErrno;
            FileMode fileMode = (flags & 0x0080) != 0 ? FileMode.Create : (flags & 0x0020) != 0 ? FileMode.OpenOrCreate : FileMode.Open;
            return errno != 0 ? null : File.OpenHandle(Text(path), fileMode, (flags & 3) == 0 ? FileAccess.Read : FileAccess.ReadWrite, FileShare.ReadWrite);
        }

        public int FileTypeOf(byte[] path, out int errno)
        {
            errno = 0;
            return Directory.Exists(Text(path)) ? 0x4000 : File.Exists(Text(path)) ? 0x8000 : -1;
        }

        public int Unlink(byte[] path)
        {
            if (ChangeErrno != 0 || !File.Exists(Text(path)))
            {
                return ChangeErrno != 0 ? ChangeErrno : 2;
            }

            File.Delete(Text(path));
            return 0;
        }

        public int Rename(byte[] from, byte[] to)
        {
            if (ChangeErrno == 0)
            {
                File.Move(Text(from), Text(to));
            }

            return ChangeErrno;
        }

        private static string Text(byte[] path) => SurrogateEscapeUtf8.Decode(path.AsSpan(0, path.Length - 1));
    }
}

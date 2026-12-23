namespace Curl.Cli;

/// <summary>
/// Pins STD-493 (BL-7005) for <see cref="DiskDataFileReader.OpensButCannotBeRead"/>: off Windows a file that opens
/// and whose read fails, as <c>/proc/self/mem</c> does, counts as curl's <c>fopen</c> counts it.
/// </summary>
[TestClass]
public sealed class DiskDataFileReaderOpensButCannotBeReadTests
{
    private const string Path = "no-such-directory/mem";

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void OpensButCannotBeRead_ReadFails_IsTrueOnlyOffWindows(bool isWindows, bool expected) =>
        Assert.AreEqual(expected, Reader(isWindows, _ => new FailingReadStream()).OpensButCannotBeRead(Path));

    [TestMethod]
    public void OpensButCannotBeRead_ReadSucceeds_IsFalse() =>
        Assert.IsFalse(Reader(false, _ => new MemoryStream()).OpensButCannotBeRead(Path));

    [TestMethod]
    public void OpensButCannotBeRead_OpenFails_IsFalse() =>
        Assert.IsFalse(Reader(false, _ => throw new UnauthorizedAccessException()).OpensButCannotBeRead(Path));

    [TestMethod]
    public void OpensButCannotBeRead_WithStandardInput_KeepsTheFileOpener() =>
        Assert.IsTrue(Reader(false, _ => new FailingReadStream()).WithStandardInput(() => new MemoryStream()).OpensButCannotBeRead(Path));

    private static DiskDataFileReader Reader(bool isWindows, Func<string, Stream> openFile) =>
        new(_ => throw new IOException(), () => new MemoryStream(), _ => default, isWindows, openFile: openFile);

    private sealed class FailingReadStream : MemoryStream
    {
        public override int ReadByte() => throw new IOException();
    }
}

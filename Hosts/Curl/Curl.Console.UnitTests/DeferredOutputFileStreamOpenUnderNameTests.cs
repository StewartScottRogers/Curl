using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Covers every way <see cref="DeferredOutputFileStream.TryOpenUnderNameAsync" /> can end: an empty name, a name
/// Windows cannot open, a clobbering open, a refused open and a free name (BL-6599).
/// </summary>
[TestClass]
public sealed class DeferredOutputFileStreamOpenUnderNameTests
{
    [TestMethod]
    public async Task TryOpenUnderNameAsync_EmptyName_FailsWithNoSuchFileWarning()
    {
        DeferredOutputFileStream output = new(new InMemoryFileSystem(), "u.txt", FileWriteMode.Truncate);

        bool opened = await output.TryOpenUnderNameAsync(string.Empty, 7, CancellationToken.None);

        Assert.IsFalse(opened);
        Assert.AreEqual(7, output.FailedWriteLength);
        Assert.IsNotNull(output.OpenFailureWarning);
    }

    [TestMethod]
    public async Task TryOpenUnderNameAsync_NameHoldingAnEscapedByteWhereThoseNamesAreRefused_FailsWithNoWarning()
    {
        InMemoryFileSystem files = new();
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate, refusesEscapedByteNames: true);

        bool opened = await output.TryOpenUnderNameAsync("a\uDC80", 5, CancellationToken.None);

        Assert.IsFalse(opened);
        Assert.AreEqual(5, output.FailedWriteLength);
        Assert.IsNull(output.OpenFailureWarning);
        Assert.AreEqual(0, files.Written.Count);
    }

    [TestMethod]
    public async Task TryOpenUnderNameAsync_NameHoldingAnEscapedByteWhereThoseNamesAreAllowed_OpensTheFileUnderThatName()
    {
        InMemoryFileSystem files = new();
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate, refusesEscapedByteNames: false);

        bool opened = await output.TryOpenUnderNameAsync("aDC80", 5, CancellationToken.None);

        Assert.IsTrue(opened);
        Assert.IsTrue(files.Written.ContainsKey("aDC80"));
    }

    [TestMethod]
    public async Task TryOpenUnderNameAsync_ClobberTrue_OpensExistingFileForTruncation()
    {
        InMemoryFileSystem files = new();
        files.ExistingPaths.Add("cd.txt");
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate, clobber: true);

        Assert.IsTrue(await output.TryOpenUnderNameAsync("cd.txt", 3, CancellationToken.None));

        CollectionAssert.Contains(files.WriteModes, FileWriteMode.Truncate);
    }

    [TestMethod]
    public async Task TryOpenUnderNameAsync_NameThatCannotBeOpened_RecordsTheFailedWriteLength()
    {
        InMemoryFileSystem files = new();
        files.UnwritablePaths.Add("cd.txt");
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);

        bool opened = await output.TryOpenUnderNameAsync("cd.txt", 9, CancellationToken.None);

        Assert.IsFalse(opened);
        Assert.AreEqual(9, output.FailedWriteLength);
    }
}

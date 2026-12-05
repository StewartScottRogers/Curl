using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins how a <c>-D</c> file shared across <c>--next</c> groups is opened: under <c>-Z</c> the first batch opens it
/// while setting up, truncating it once and appending for each later group, so every group's header lines stay, as
/// curl 8.23.0 does (measured 2026-12-02, BL-6235, STD-275); without <c>-Z</c> each group truncates it.
/// </summary>
[TestClass]
public sealed class ParallelDumpHeaderAcrossNextGroupsTests
{
    private const string HeaderLines = "Content-Length: 10\r\nAccept-ranges: bytes\r\n\r\n";

    private readonly InMemoryFileSystem outputFiles = new() { AppendsToWrittenContent = true };

    private readonly FileProtocolHandler fileHandler =
        new(new InMemoryFileSystem { ReadContent = Encoding.ASCII.GetBytes("0123456789") });

    [TestMethod]
    public async Task RunAsync_ParallelGroupsShareOneDumpHeaderFile_KeepsEveryGroupsHeaders()
    {
        int exitCode = await RunAsync(
            ["-Z", "-s", "-D", "h.txt", "-o", "a", "file:///s", "--next", "-D", "h.txt", "-o", "b", "file:///s", "--next", "-D", "h.txt", "-o", "c", "file:///s"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(HeaderLines + HeaderLines + HeaderLines, WrittenText("h.txt"));
        Assert.AreEqual(FileWriteMode.Truncate, outputFiles.WriteModes.First(), "the run's first open truncates");
    }

    [TestMethod]
    public async Task RunAsync_ParallelGroupsShareOneDumpHeaderFile_OnlyTheFirstOpenOfItTruncates()
    {
        await RunAsync(
            ["-Z", "-s", "-D", "h.txt", "file:///s", "--next", "-D", "h.txt", "file:///s", "--next", "-D", "h.txt", "file:///s"]);

        Assert.AreEqual(1, outputFiles.WriteModes.Count(mode => mode == FileWriteMode.Truncate));
    }

    [TestMethod]
    public async Task RunAsync_ParallelGroupsDumpToDifferentFiles_EachGroupsFileIsTruncated()
    {
        outputFiles.ExistingContent["x.txt"] = Encoding.ASCII.GetBytes("OLDX");
        outputFiles.ExistingContent["y.txt"] = Encoding.ASCII.GetBytes("OLDY");

        await RunAsync(["-Z", "-s", "-D", "x.txt", "-o", "a", "file:///s", "--next", "-D", "y.txt", "-o", "b", "file:///s"]);

        Assert.AreEqual(HeaderLines, WrittenText("x.txt"));
        Assert.AreEqual(HeaderLines, WrittenText("y.txt"));
    }

    [TestMethod]
    public async Task RunAsync_SerialGroupsShareOneDumpHeaderFile_EachGroupTruncatesIt()
    {
        await RunAsync(["-s", "-D", "h.txt", "-o", "a", "file:///s", "--next", "-D", "h.txt", "-o", "b", "file:///s"]);

        Assert.AreEqual(HeaderLines, WrittenText("h.txt"));
    }

    [TestMethod]
    public async Task RunAsync_OneParallelGroupDumpsSeveralUrlsToOneFile_KeepsEveryUrlsHeaders()
    {
        await RunAsync(["-Z", "-s", "-D", "h.txt", "-o", "a", "file:///s", "-o", "b", "file:///s"]);

        Assert.AreEqual(HeaderLines + HeaderLines, WrittenText("h.txt"));
    }

    private string WrittenText(string path) => Encoding.ASCII.GetString(outputFiles.Written[path].ToArray());

    private Task<int> RunAsync(string[] arguments) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([fileHandler])),
                outputFiles,
                outputFiles,
                new MemoryStream(),
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                outputPaths: outputFiles)
            .RunAsync(arguments);
}

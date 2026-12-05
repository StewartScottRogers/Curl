using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins the heads a <c>-D</c> file shared across <c>--next</c> groups holds after a <c>-Z --parallel-max M</c> run:
/// those of the last M+1 groups, as curl 8.23.0 leaves (measured 2026-12-03 against a loopback HTTP server, BL-6248).
/// curl sets the first M+1 transfers up before any is performed, then sets one more up each time one is added, and
/// setting a group's first transfer up truncates the file, so the heads of the transfers that finished before are lost.
/// </summary>
[TestClass]
public sealed class ParallelMaxDumpHeaderTests
{
    private const string HeaderLines = "Content-Length: 10\r\nAccept-ranges: bytes\r\n\r\n";

    private readonly InMemoryFileSystem outputFiles = new() { AppendsToWrittenContent = true };

    private readonly FileProtocolHandler fileHandler =
        new(new InMemoryFileSystem { ReadContent = Encoding.ASCII.GetBytes("0123456789") });

    [TestMethod]
    [DataRow(1, 3, 2)]
    [DataRow(1, 6, 2)]
    [DataRow(2, 3, 3)]
    [DataRow(2, 6, 3)]
    [DataRow(3, 4, 4)]
    [DataRow(3, 6, 4)]
    [DataRow(1, 1, 1)]
    [DataRow(1, 2, 2)]
    [DataRow(2, 2, 2)]
    public async Task RunAsync_ParallelMaxLimitsTransfers_DumpHeaderFileKeepsTheHeadsOfTheLastMaxPlusOneGroups(int parallelMax, int groups, int expectedHeads)
    {
        int exitCode = await RunAsync(ArgumentsOf(parallelMax, groups));

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Concat(Enumerable.Repeat(HeaderLines, expectedHeads)), WrittenText("h.txt"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelMaxLimitsTransfers_HeadsOfEarlierGroupsAreTruncatedAwayNotTheLastOnes()
    {
        outputFiles.ExistingContent["h.txt"] = Encoding.ASCII.GetBytes("OLD");

        await RunAsync(ArgumentsOf(parallelMax: 1, groups: 4));

        Assert.AreEqual(HeaderLines + HeaderLines, WrittenText("h.txt"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelMaxLimitsTransfers_LaterGroupsWithOtherFilesKeepTheirOwnHeads()
    {
        await RunAsync(["-Z", "--parallel-max", "1", "-s", "-D", "x.txt", "-o", "a", "file:///s", "--next", "-D", "y.txt", "-o", "b", "file:///s", "--next", "-D", "x.txt", "-o", "c", "file:///s"]);

        Assert.AreEqual(HeaderLines, WrittenText("x.txt"));
        Assert.AreEqual(HeaderLines, WrittenText("y.txt"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelMaxLimitsTransfersInOneGroup_NothingIsTruncatedPastTheFirstBatch()
    {
        await RunAsync(["-Z", "--parallel-max", "1", "-s", "-D", "h.txt", "-o", "a", "file:///s", "-o", "b", "file:///s", "-o", "c", "file:///s"]);

        Assert.AreEqual(HeaderLines + HeaderLines + HeaderLines, WrittenText("h.txt"));
    }

    [TestMethod]
    public async Task RunAsync_LaterGroupsDumpHeadersToStandardOutput_NothingIsTruncatedForThem()
    {
        await RunAsync(["-Z", "--parallel-max", "1", "-s", "-D", "h.txt", "-o", "a", "file:///s", "--next", "-D", "-", "-o", "b", "file:///s", "--next", "-D", "-", "-o", "c", "file:///s"]);

        Assert.AreEqual(HeaderLines, WrittenText("h.txt"));
        Assert.AreEqual(1, outputFiles.WriteModes.Count(mode => mode == FileWriteMode.Truncate) - 3, "only the first group's -D file and the three -o files truncate");
    }

    [TestMethod]
    public async Task RunAsync_LaterGroupsDumpHeadersToAFileThatCannotBeSought_TheTransferWritesToTheFileKeptOpenFromSetUp()
    {
        outputFiles.UnseekablePaths.Add("h.txt");

        int exitCode = await RunAsync(ArgumentsOf(parallelMax: 1, groups: 3));

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(HeaderLines, WrittenText("h.txt"), "the last group's transfer writes its head to the file kept open");
    }

    [TestMethod]
    public async Task RunAsync_LaterGroupsDumpHeadersToAFileThatCannotBeTruncated_TheTransferReportsItsOwnOpen()
    {
        outputFiles.UntruncatablePaths.Add("h.txt");

        int exitCode = await RunAsync(ArgumentsOf(parallelMax: 1, groups: 3));

        Assert.AreEqual(23, exitCode);
    }

    private static string[] ArgumentsOf(int parallelMax, int groups)
    {
        List<string> arguments = ["-Z", "--parallel-max", parallelMax.ToString(System.Globalization.CultureInfo.InvariantCulture), "-s"];
        for (int group = 0; group < groups; group++)
        {
            if (group > 0)
            {
                arguments.Add("--next");
            }

            arguments.AddRange(["-D", "h.txt", "-o", "o" + group.ToString(System.Globalization.CultureInfo.InvariantCulture), "file:///s"]);
        }

        return [.. arguments];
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

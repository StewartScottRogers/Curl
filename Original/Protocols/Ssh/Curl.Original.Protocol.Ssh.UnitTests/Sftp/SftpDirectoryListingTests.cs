using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using static Curl.Ssh.Fakes.SshTestEncoding;

namespace Curl.Original.Protocol.Ssh.Sftp;

/// <summary>
/// Pins <see cref="SftpDirectoryListing" /> against an in-memory peer: the SFTP requests
/// byte for byte, the bytes written and the outcome of each case measured 2026-09-29 with
/// curl 8.21.0 (libssh2 1.11.1, Schannel build) against OpenSSH 10.2, once with its own
/// <c>sftp-server</c> and once with a scripted SFTP subsystem that logged every request
/// (BL-570, ADR-0241).
/// </summary>
[TestClass]
public sealed class SftpDirectoryListingTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const uint Directory = 0x41ED;

    private const uint SymbolicLink = 0xA1FF;

    // What OpenSSH's sftp-server sent for a directory holding a file, a subdirectory, a
    // symbolic link and a broken one, in its order, and the lines curl printed for them.
    private static readonly byte[][] OpenSshEntries =
    [
        SftpServerScript.Entry("sub", "drwxr-xr-x    2 stewart_rogers stewart_rogers     4096 Jan  1  2026 sub", Directory),
        SftpServerScript.Entry("a.txt", "-rw-r--r--    1 stewart_rogers stewart_rogers        6 Jan  1  2026 a.txt"),
        SftpServerScript.Entry("..", "drwxr-xr-x    4 stewart_rogers stewart_rogers     4096 Sep 29 12:51 ..", Directory),
        SftpServerScript.Entry("broken", "lrwxrwxrwx    1 stewart_rogers stewart_rogers       19 Sep 29 12:50 broken", SymbolicLink),
        SftpServerScript.Entry(".", "drwxr-xr-x    3 stewart_rogers stewart_rogers     4096 Sep 29 12:50 .", Directory),
        SftpServerScript.Entry("link", "lrwxrwxrwx    1 stewart_rogers stewart_rogers        5 Sep 29 12:50 link", SymbolicLink),
        SftpServerScript.Entry("b.bin", "-rw-r--r--    1 stewart_rogers stewart_rogers        3 Jan  1  2026 b.bin"),
    ];

    private static readonly string OpenSshListing =
        "drwxr-xr-x    2 stewart_rogers stewart_rogers     4096 Jan  1  2026 sub\n" +
        "-rw-r--r--    1 stewart_rogers stewart_rogers        6 Jan  1  2026 a.txt\n" +
        "drwxr-xr-x    4 stewart_rogers stewart_rogers     4096 Sep 29 12:51 ..\n" +
        "lrwxrwxrwx    1 stewart_rogers stewart_rogers       19 Sep 29 12:50 broken -> /nonexistent/target\n" +
        "drwxr-xr-x    3 stewart_rogers stewart_rogers     4096 Sep 29 12:50 .\n" +
        "lrwxrwxrwx    1 stewart_rogers stewart_rogers        5 Sep 29 12:50 link -> a.txt\n" +
        "-rw-r--r--    1 stewart_rogers stewart_rogers        3 Jan  1  2026 b.bin\n";

    private static readonly byte[] FileEntry = SftpServerScript.Entry("f", "LONG-f");

    private static readonly byte[] LinkEntry = SftpServerScript.Entry("l", "LONG-l", SymbolicLink);

    [TestMethod]
    public async Task ListAsync_OpenSshDirectory_WritesEachLongNameAndFollowsTheLinksAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, OpenSshEntries)
            .Names(3, Name("/nonexistent/target"))
            .Names(4, Name("a.txt"))
            .Status(5, SftpStatusCode.EndOfFile)
            .Status(6, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/home/stewart_rogers/bl570/list/");

        Diagnostics.AssertText("output", OpenSshListing, Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual(OpenSshListing, Encoding.UTF8.GetString(outcome.Output));
        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(541)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(541)), outcome.Result, "-w '%{size_download}' printed 541, as measured");
        Assert.AreEqual((541L, (long?)null), outcome.Progress[^1]);
        AssertRequests(
            outcome,
            [SftpPacketType.Init, 0, 0, 0, 3],
            Join([SftpPacketType.RealPath], UInt32(0), Name(".")),
            SftpServerScript.OpenDirectoryRequest("/home/stewart_rogers/bl570/list/"),
            SftpServerScript.ReadDirectoryRequest(2),
            SftpServerScript.ReadLinkRequest("/home/stewart_rogers/bl570/list/broken", 3),
            SftpServerScript.ReadLinkRequest("/home/stewart_rogers/bl570/list/link", 4),
            SftpServerScript.ReadDirectoryRequest(5),
            SftpServerScript.CloseRequest(6));
    }

    [TestMethod]
    public async Task ListAsync_ListOnly_WritesOnlyTheNamesWithoutReadingLinksAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, OpenSshEntries)
            .Status(3, SftpStatusCode.EndOfFile)
            .Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/", listOnly: true);

        Diagnostics.AssertText("output", "sub\na.txt\n..\nbroken\n.\nlink\nb.bin\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("sub\na.txt\n..\nbroken\n.\nlink\nb.bin\n", Encoding.UTF8.GetString(outcome.Output));
        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(33)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(33)), outcome.Result);
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.ReadDirectoryRequest(3), SftpServerScript.CloseRequest(4));
    }

    [TestMethod]
    [DataRow(false, "drwxr-xr-x    4 u u     4096 Sep 29 12:51 ..\ndrwxr-xr-x    2 u u     4096 Sep 29 12:50 .\n", DisplayName = "long names, as measured")]
    [DataRow(true, "..\n.\n", DisplayName = "-l, as measured")]
    public async Task ListAsync_EmptyDirectory_WritesItsDotEntriesAsMeasured(bool listOnly, string expected)
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(
                2,
                SftpServerScript.Entry("..", "drwxr-xr-x    4 u u     4096 Sep 29 12:51 ..", Directory),
                SftpServerScript.Entry(".", "drwxr-xr-x    2 u u     4096 Sep 29 12:50 .", Directory))
            .Status(3, SftpStatusCode.EndOfFile)
            .Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/emptydir/", listOnly);

        Diagnostics.AssertText("output", expected, Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual(expected, Encoding.UTF8.GetString(outcome.Output));
    }

    [TestMethod]
    public async Task ListAsync_NamesOverSeveralAnswers_SendsAReadDirectoryForEach()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, FileEntry)
            .Names(3, SftpServerScript.Entry("g", "LONG-g"))
            .Status(4, SftpStatusCode.EndOfFile)
            .Status(5, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/");

        Diagnostics.AssertText("output", "LONG-f\nLONG-g\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\nLONG-g\n", Encoding.UTF8.GetString(outcome.Output));
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.ReadDirectoryRequest(3), SftpServerScript.ReadDirectoryRequest(4), SftpServerScript.CloseRequest(5));
    }

    [TestMethod]
    public async Task ListAsync_AnswerOfNoNames_EndsTheListingAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Names(2).Status(3, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/zeronames/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(0)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(0)), outcome.Result);
        Diagnostics.AssertBytes("output", [], outcome.Output);
        Assert.IsEmpty(outcome.Output);
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.CloseRequest(3));
    }

    [TestMethod]
    public async Task ListAsync_HomeDirectoryPath_OpensAndReadsLinksUnderTheHomeDirectoryAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, FileEntry, LinkEntry)
            .Names(3, Name("tgt"))
            .Status(4, SftpStatusCode.EndOfFile)
            .Status(5, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/~/sub/");

        Diagnostics.AssertText("output", "LONG-f\nLONG-l -> tgt\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\nLONG-l -> tgt\n", Encoding.UTF8.GetString(outcome.Output));
        List<byte[]> requests = Requests(outcome);
        CollectionAssert.AreEqual(SftpServerScript.OpenDirectoryRequest("/home/fake/sub/"), requests[2]);
        CollectionAssert.AreEqual(SftpServerScript.ReadLinkRequest("/home/fake/sub/l", 3), requests[4]);
    }

    [TestMethod]
    public async Task ListAsync_EscapedSlash_OpensTheDecodedDirectoryAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Status(2, SftpStatusCode.EndOfFile).Status(3, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/x%2F");

        Diagnostics.AssertBytes("request 2 (OPENDIR)", SftpServerScript.OpenDirectoryRequest("/d/x/"), Requests(outcome)[2]);
        CollectionAssert.AreEqual(SftpServerScript.OpenDirectoryRequest("/d/x/"), Requests(outcome)[2]);
    }

    [TestMethod]
    public async Task ListAsync_ReadLinkAnsweredWithOk_PrintsTheEntrysOwnNameAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, FileEntry, LinkEntry)
            .Status(3, SftpStatusCode.Ok)
            .Status(4, SftpStatusCode.EndOfFile)
            .Status(5, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/readlinkok/");

        Diagnostics.AssertText("output", "LONG-f\nLONG-l -> l\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\nLONG-l -> l\n", Encoding.UTF8.GetString(outcome.Output));
        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(19)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(19)), outcome.Result);
    }

    [TestMethod]
    [DataRow(false, "LONG-abcdef\nLONG-ghijkl\n", "LONG-abcde", DisplayName = "long names")]
    [DataRow(true, "abcdef\nghijkl\n", "abcdef\nghi", DisplayName = "-l")]
    public async Task ListAsync_ListingOverTheMaxFileSize_WritesTheBytesUnderItAndEndsWithExit63ThenCloses(bool listOnly, string whole, string expected)
    {
        Assert.IsGreaterThan(10, whole.Length);
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, SftpServerScript.Entry("abcdef", "LONG-abcdef"), SftpServerScript.Entry("ghijkl", "LONG-ghijkl"))
            .Status(3, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/", listOnly, maxFileSize: 10);

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.FilesizeExceeded, "Exceeded the maximum allowed file size (10) with 10 bytes", 10)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.FilesizeExceeded, "Exceeded the maximum allowed file size (10) with 10 bytes", 10)), outcome.Result);
        Diagnostics.AssertText("output", expected, Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual(expected, Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual((10L, (long?)null), outcome.Progress[^1]);
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.CloseRequest(3));
    }

    [TestMethod]
    [DataRow(false, null, DisplayName = "long names, no limit")]
    [DataRow(false, 0L, DisplayName = "long names, 0 is no limit")]
    [DataRow(false, 24L, DisplayName = "long names, exactly the listing")]
    [DataRow(true, null, DisplayName = "-l, no limit")]
    [DataRow(true, 0L, DisplayName = "-l, 0 is no limit")]
    [DataRow(true, 14L, DisplayName = "-l, exactly the listing")]
    public async Task ListAsync_ListingWithinTheMaxFileSize_WritesTheWholeListing(bool listOnly, long? maxFileSize)
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, SftpServerScript.Entry("abcdef", "LONG-abcdef"), SftpServerScript.Entry("ghijkl", "LONG-ghijkl"))
            .Status(3, SftpStatusCode.EndOfFile)
            .Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/", listOnly, maxFileSize);

        string expected = listOnly ? "abcdef\nghijkl\n" : "LONG-abcdef\nLONG-ghijkl\n";
        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(expected.Length)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(expected.Length)), outcome.Result);
        Diagnostics.AssertText("output", expected, Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual(expected, Encoding.UTF8.GetString(outcome.Output));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "failed status, as measured")]
    [DataRow(true, DisplayName = "no names, as measured")]
    public async Task ListAsync_ReadLinkFails_EndsWithExit27AfterTheLinesSoFarAndStillClosesAsMeasured(bool answerNoNames)
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Names(2, FileEntry, LinkEntry);
        script = answerNoNames ? script.Names(3) : script.Status(3, 2);
        script.Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/readlinkfail/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.OutOfMemory, "Out of memory", 7)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.OutOfMemory, "Out of memory", 7)), outcome.Result);
        Diagnostics.AssertText("output", "LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.ReadLinkRequest("/d/readlinkfail/l", 3), SftpServerScript.CloseRequest(4));
    }

    [TestMethod]
    [DataRow(3u, CurlExitCode.RemoteAccessDenied, "Permission denied", DisplayName = "permission denied, as measured")]
    [DataRow(2u, CurlExitCode.RemoteFileNotFound, "No such file or directory", DisplayName = "no such file")]
    [DataRow(4u, CurlExitCode.Ssh, "Operation failed", DisplayName = "failure")]
    public async Task ListAsync_ReadDirectoryFails_EndsWithTheStatussExitCodeAfterTheLinesSoFarAsMeasured(uint status, CurlExitCode exitCode, string description)
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Names(2, FileEntry).Status(3, status).Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/readdirfail/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(exitCode, $"Could not open remote file for reading: {description} :: -31", 7)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(exitCode, $"Could not open remote file for reading: {description} :: -31", 7)), outcome.Result);
        Diagnostics.AssertText("output", "LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        AssertRequests(outcome, 3, SftpServerScript.ReadDirectoryRequest(2), SftpServerScript.ReadDirectoryRequest(3), SftpServerScript.CloseRequest(4));
    }

    [TestMethod]
    [DataRow(1u, CurlExitCode.Ssh, "Unknown error in libssh2", DisplayName = "end of file, as measured")]
    [DataRow(2u, CurlExitCode.RemoteFileNotFound, "No such file or directory", DisplayName = "missing directory, as measured")]
    [DataRow(3u, CurlExitCode.RemoteAccessDenied, "Permission denied", DisplayName = "permission denied, as measured")]
    [DataRow(4u, CurlExitCode.Ssh, "Operation failed", DisplayName = "failure, as measured")]
    public async Task ListAsync_OpenDirectoryFails_ThrowsTheStatussExitCodeWithoutAClose(uint status, CurlExitCode exitCode, string description)
    {
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Status(1, status);
        ScriptedConnection connection = new(script.Bytes);

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(
            async () => await List(connection, "/d/opendir/"));

        Diagnostics.Assert("exit code", exitCode, failure.ExitCode);
        Assert.AreEqual(exitCode, failure.ExitCode);
        Diagnostics.AssertText("message", "Could not open directory for reading: " + description, failure.Message);
        Assert.AreEqual("Could not open directory for reading: " + description, failure.Message);
        Assert.HasCount(3, SftpServerScript.SftpRequests(connection.Written), "no close without a handle, as measured");
    }

    [TestMethod]
    public async Task ListAsync_OpenDirectoryAnsweredWithOk_WaitsForTheHandleAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .HomeDirectory()
            .Status(1, SftpStatusCode.Ok)
            .Handle()
            .Names(2, FileEntry)
            .Status(3, SftpStatusCode.EndOfFile)
            .Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/opendirok/");

        Diagnostics.AssertText("output", "LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
    }

    [TestMethod]
    public async Task ListAsync_EntryWithoutPermissionsOrLongName_WritesAnEmptyLineAndReadsNoLinkAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, Join(Name("x"), Name("LONG-x"), UInt32(0)), Join(Name("y"), Name(string.Empty), UInt32(1), UInt32(0), UInt32(7)))
            .Status(3, SftpStatusCode.EndOfFile)
            .Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/noperms/");

        Diagnostics.AssertText("output", "LONG-x\n\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-x\n\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.HasCount(6, Requests(outcome));
    }

    [TestMethod]
    public async Task ListAsync_EntryWithEveryAttribute_FindsTheLinkAmongThemAsMeasured()
    {
        byte[] everyAttribute = Join(
            Name("a"),
            Name("LONG-a"),
            UInt32(0x8000000F),
            UInt32(0),
            UInt32(9),
            UInt32(1),
            UInt32(2),
            UInt32(SymbolicLink),
            UInt32(3),
            UInt32(4),
            UInt32(1),
            Name("name@example"),
            Name("data"));
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, everyAttribute, FileEntry)
            .Names(3, Name("tgt"))
            .Status(4, SftpStatusCode.EndOfFile)
            .Status(5, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/allattrs/");

        Diagnostics.AssertText("output", "LONG-a -> tgt\nLONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-a -> tgt\nLONG-f\n", Encoding.UTF8.GetString(outcome.Output));
    }

    [TestMethod]
    public async Task ListAsync_NulInsideANameOrTarget_PrintsUpToItAsCurlsCStringsDo()
    {
        byte[] link = Join(String("l\0x"u8.ToArray()), String("LONG-l\0hidden"u8.ToArray()), UInt32(4), UInt32(SymbolicLink));
        SftpServerScript script = SftpServerScript.Started()
            .OpenedDirectory()
            .Names(2, link)
            .Sftp(Join([SftpPacketType.Name], UInt32(3), UInt32(1), String("tgt\0more"u8.ToArray())))
            .Status(4, SftpStatusCode.EndOfFile)
            .Status(5, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/");

        Diagnostics.AssertText("output", "LONG-l -> tgt\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-l -> tgt\n", Encoding.UTF8.GetString(outcome.Output));
        CollectionAssert.AreEqual(SftpServerScript.ReadLinkRequest("/d/l", 3), Requests(outcome)[4]);
    }

    [TestMethod]
    public async Task ListAsync_NoBody_StatsTheDirectoryAndStopsBeforeOpeningItAsMeasured()
    {
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Status(1, SftpStatusCode.Ok);
        ScriptedConnection connection = new(script.Bytes);
        MemoryStream output = new();
        Diagnostics.ArrangeTransfer("/d/", script.Bytes);
        Diagnostics.Arrange("options", "no body");

        TransferResult result = await new SftpDirectoryListing(SftpSessionTests.Transport(connection))
            .ListAsync("/d/", listOnly: false, noBody: true, output, new RecordingProgress(), CancellationToken.None);

        Diagnostics.Act("result", result);
        Diagnostics.ActBytes("output", output.ToArray());
        Diagnostics.ActSftpRequests(connection.Written);
        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Success(0)), result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Success(0)), result);
        Assert.AreEqual(0, output.Length);
        List<byte[]> requests = [.. SftpServerScript.SftpRequests(connection.Written)];
        Diagnostics.DiffRequests(requests, 2, [SftpServerScript.StatRequest("/d/", 1)]);
        Assert.HasCount(3, requests, "INIT, REALPATH and the STAT for the file time");
        CollectionAssert.AreEqual(SftpServerScript.StatRequest("/d/", 1), requests[2]);
    }

    [TestMethod]
    public async Task ListAsync_ConnectionEndsDuringTheListing_EndsWithExit79AndTheBytesSoFar()
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Names(2, FileEntry);

        Outcome outcome = await ListAsync(script, "/d/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 7)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 7)), outcome.Result);
        Diagnostics.AssertText("output", "LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
        Assert.AreEqual("LONG-f\n", Encoding.UTF8.GetString(outcome.Output));
    }

    [TestMethod]
    public async Task ListAsync_ReadDirectoryAnsweredWithAnotherType_EndsWithExit79()
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Handle(2).Status(3, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 0)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 0)), outcome.Result);
    }

    [TestMethod]
    public async Task ListAsync_ReadLinkAnsweredWithAnotherType_EndsWithExit79()
    {
        SftpServerScript script = SftpServerScript.Started().OpenedDirectory().Names(2, LinkEntry).Handle(3).Status(4, SftpStatusCode.Ok);

        Outcome outcome = await ListAsync(script, "/d/");

        Diagnostics.AssertResult(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 0)), outcome.Result);
        Assert.AreEqual(HomeReportingResult.Of(TransferResult.Failure(CurlExitCode.Ssh, "Error in the SSH layer", 0)), outcome.Result);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "before REALPATH is answered")]
    [DataRow(true, DisplayName = "before OPENDIR is answered")]
    public async Task ListAsync_ConnectionEndsBeforeTheListing_ThrowsExit79(bool homeDirectoryAnswered)
    {
        SftpServerScript script = SftpServerScript.Started();
        script = homeDirectoryAnswered ? script.HomeDirectory() : script;

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(
            async () => await List(new ScriptedConnection(script.Bytes), "/d/"));

        Diagnostics.Assert("exit code", CurlExitCode.Ssh, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.Ssh, failure.ExitCode);
        Diagnostics.AssertText("message", "Error in the SSH layer", failure.Message);
        Assert.AreEqual("Error in the SSH layer", failure.Message);
    }

    [TestMethod]
    [DataRow(2u, DisplayName = "no such file")]
    [DataRow(10u, DisplayName = "no such path")]
    public async Task ListAsync_CreateDirectoriesAndOpenDirectoryFindsNoDirectory_MakesEveryDirectoryThenOpensAgainAsCurl824Does(uint openStatus)
    {
        SftpServerScript script = SftpServerScript.Started()
            .HomeDirectory()
            .Status(1, openStatus)
            .Status(2, SftpStatusCode.Ok)
            .Status(3, 11)
            .Handle(4)
            .Names(5, FileEntry)
            .Status(6, SftpStatusCode.EndOfFile)
            .Status(7, SftpStatusCode.Ok);
        ScriptedConnection connection = new(script.Bytes);
        RequestCountingTransferEvents events = new(connection);
        MemoryStream output = new();
        Diagnostics.ArrangeTransfer("/d1/d2/", script.Bytes);

        TransferResult result = await new SftpDirectoryListing(SftpSessionTests.Transport(connection)) { CreateDirectories = true, Events = events }
            .ListAsync("/d1/d2/", listOnly: false, noBody: false, output, new RecordingProgress(), CancellationToken.None);
        Diagnostics.Act("result", result);
        Diagnostics.ActSftpRequests(connection.Written);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("LONG-f\n", Encoding.UTF8.GetString(output.ToArray()));
        CollectionAssert.AreEqual(new[] { "3: SFTP: creating directory '/d1'", "4: SFTP: creating directory '/d1/d2'" }, events.Lines);
        List<byte[]> requests = SftpServerScript.SftpRequests(connection.Written);
        CollectionAssert.AreEqual(
            new[]
            {
                SftpServerScript.OpenDirectoryRequest("/d1/d2/", 1),
                SftpServerScript.MakeDirectoryRequest("/d1", 2),
                SftpServerScript.MakeDirectoryRequest("/d1/d2", 3),
                SftpServerScript.OpenDirectoryRequest("/d1/d2/", 4),
                SftpServerScript.ReadDirectoryRequest(5),
                SftpServerScript.ReadDirectoryRequest(6),
                SftpServerScript.CloseRequest(7),
            },
            requests.Skip(2).ToArray());
    }

    [TestMethod]
    public async Task ListAsync_CreateDirectoriesAndSecondOpenDirectoryFails_ThrowsOpenDirectoryFailedWithoutAThirdOpen()
    {
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Status(1, 2).Status(2, SftpStatusCode.Ok).Status(3, 3);
        ScriptedConnection connection = new(script.Bytes);

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(
            async () => await new SftpDirectoryListing(SftpSessionTests.Transport(connection)) { CreateDirectories = true }
                .ListAsync("/d1/", listOnly: false, noBody: false, new MemoryStream(), new RecordingProgress(), CancellationToken.None));

        Diagnostics.ActFailure(failure);
        Assert.AreEqual(CurlExitCode.RemoteAccessDenied, failure.ExitCode);
        Assert.AreEqual("Could not open directory for reading: Permission denied", failure.Message);
        Assert.HasCount(5, SftpServerScript.SftpRequests(connection.Written), "INIT, REALPATH, OPENDIR, MKDIR, OPENDIR");
    }

    [TestMethod]
    [DataRow(3u, DisplayName = "permission denied")]
    [DataRow(4u, DisplayName = "failure")]
    public async Task ListAsync_CreateDirectoriesAndOpenDirectoryFailsOtherwise_MakesNoDirectory(uint status)
    {
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Status(1, status);
        ScriptedConnection connection = new(script.Bytes);

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(
            async () => await new SftpDirectoryListing(SftpSessionTests.Transport(connection)) { CreateDirectories = true }
                .ListAsync("/d1/", listOnly: false, noBody: false, new MemoryStream(), new RecordingProgress(), CancellationToken.None));

        Diagnostics.ActFailure(failure);
        Assert.StartsWith("Could not open directory for reading", failure.Message);
        Assert.HasCount(3, SftpServerScript.SftpRequests(connection.Written), "no MKDIR");
    }

    [TestMethod]
    public async Task ListAsync_CreateDirectoriesAndMakeDirectoryFails_ThrowsTheStatussExitCodeText()
    {
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Status(1, 2).Status(2, 5);
        ScriptedConnection connection = new(script.Bytes);

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(
            async () => await new SftpDirectoryListing(SftpSessionTests.Transport(connection)) { CreateDirectories = true }
                .ListAsync("/d1/d2/", listOnly: false, noBody: false, new MemoryStream(), new RecordingProgress(), CancellationToken.None));

        Diagnostics.ActFailure(failure);
        Assert.AreEqual(CurlExitCode.Ssh, failure.ExitCode);
        Assert.AreEqual("Error in the SSH layer", failure.Message);
        Assert.HasCount(4, SftpServerScript.SftpRequests(connection.Written), "no second MKDIR, no second OPENDIR");
    }

    private async Task<TransferResult> List(ScriptedConnection connection, string urlPath)
    {
        Diagnostics.Arrange("url path", urlPath);
        using (Diagnostics.Phase("list"))
        {
            try
            {
                TransferResult result = await new SftpDirectoryListing(SftpSessionTests.Transport(connection))
                    .ListAsync(urlPath, listOnly: false, noBody: false, new MemoryStream(), new RecordingProgress(), CancellationToken.None);
                Diagnostics.Act("result", result);
                return result;
            }
            catch (SshTransferException failure)
            {
                Diagnostics.ActFailure(failure);
                Diagnostics.ActSftpRequests(connection.Written);
                throw;
            }
        }
    }

    private async Task<Outcome> ListAsync(SftpServerScript script, string urlPath, bool listOnly = false, long? maxFileSize = null)
    {
        Diagnostics.ArrangeTransfer(urlPath, script.Bytes);
        Diagnostics.Arrange("list only, max file size", $"{listOnly}, {maxFileSize?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "(none)"}");
        ScriptedConnection connection = new(script.Bytes);
        MemoryStream output = new();
        RecordingProgress progress = new();
        TransferResult result;
        using (Diagnostics.Phase("list"))
        {
            result = await new SftpDirectoryListing(SftpSessionTests.Transport(connection))
                .ListAsync(urlPath, listOnly, noBody: false, output, progress, CancellationToken.None, maxFileSize: maxFileSize);
        }

        Outcome outcome = new(result, output.ToArray(), progress.Reports, connection.Written);
        Diagnostics.ActTransfer(outcome.Result, outcome.Output, outcome.Progress);
        Diagnostics.ActSftpRequests(outcome.Written);
        return outcome;
    }

    private static List<byte[]> Requests(Outcome outcome) => SftpServerScript.SftpRequests(outcome.Written);

    private void AssertRequests(Outcome outcome, params byte[][] expected) => AssertRequests(outcome, 0, expected);

    private void AssertRequests(Outcome outcome, int skipped, params byte[][] expected)
    {
        List<byte[]> requests = Requests(outcome);
        Diagnostics.DiffRequests(requests, skipped, expected);
        Assert.HasCount(skipped + expected.Length, requests);
        for (int index = 0; index < expected.Length; index++)
        {
            CollectionAssert.AreEqual(expected[index], requests[skipped + index], $"request {skipped + index}");
        }
    }

    private sealed record Outcome(TransferResult Result, byte[] Output, List<(long, long?)> Progress, byte[] Written);

    private sealed class RecordingProgress : ITransferProgress
    {
        internal List<(long, long?)> Reports { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Reports.Add((bytesSoFar, expectedTotal));

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }
}

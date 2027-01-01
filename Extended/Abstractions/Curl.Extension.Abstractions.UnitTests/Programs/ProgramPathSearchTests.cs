namespace Curl.Extension.Abstractions.Programs;

/// <summary>Checks that a program named without a path is found in the absolute <c>PATH</c> directories only (EXT-345, ADR-2052).</summary>
[TestClass]
public sealed class ProgramPathSearchTests
{
    [TestMethod]
    public void Find_OnPosix_GivesTheFullPathInTheFirstDirectoryHoldingTheName() =>
        Assert.AreEqual("/usr/bin/whoami", Posix("/empty:/usr/bin:/bin", "/usr/bin/whoami", "/bin/whoami").Find("whoami"));

    [TestMethod]
    public void Find_OnWindows_GivesTheFullPathInTheFirstDirectoryHoldingTheName() =>
        Assert.AreEqual(@"C:\tools\whoami.exe", Windows(@"C:\empty;C:\tools;C:\Windows", @"C:\tools\whoami.exe", @"C:\Windows\whoami.exe").Find("whoami.exe"));

    [TestMethod]
    public void Find_OnWindowsNameWithoutAnExtension_FindsTheExe() =>
        Assert.AreEqual(@"C:\tools\node.exe", Windows(@"C:\tools", @"C:\tools\node", @"C:\tools\node.exe").Find("node"));

    // An empty entry is the current directory to a POSIX shell, and a relative one is under it.
    [TestMethod]
    [DataRow(":.:bin:./x:..:")]
    [DataRow("")]
    [DataRow(null)]
    public void Find_OnPosix_NeverLooksInTheCurrentDirectory(string? path) =>
        Assert.IsNull(new ProgramPathSearch(path, isWindows: false, _ => true).Find("whoami"));

    [TestMethod]
    [DataRow(@";.;bin;..;C:;C:bin;\bin;1:\bin;CC\;"".""")]
    [DataRow(null)]
    public void Find_OnWindows_NeverLooksInTheCurrentDirectory(string? path) =>
        Assert.IsNull(new ProgramPathSearch(path, isWindows: true, _ => true).Find("whoami.exe"));

    [TestMethod]
    [DataRow("bin/server")]
    [DataRow("./server")]
    public void Find_OnPosix_RelativePath_IsNotFound(string program) =>
        Assert.IsNull(new ProgramPathSearch("/bin", isWindows: false, _ => true).Find(program));

    [TestMethod]
    [DataRow(@".\server.exe")]
    [DataRow("bin/server.exe")]
    [DataRow("C:server.exe")]
    public void Find_OnWindows_RelativePath_IsNotFound(string program) =>
        Assert.IsNull(new ProgramPathSearch(@"C:\bin", isWindows: true, _ => true).Find(program));

    [TestMethod]
    [DataRow("/opt/server", false)]
    [DataRow("/servers/x.exe", true)]
    [DataRow(@"\servers\x.exe", true)]
    [DataRow("C:/servers/x.exe", true)]
    [DataRow(@"C:\servers\x.exe", true)]
    public void Find_PathFromTheRoot_IsGivenAsItIs(string program, bool isWindows) =>
        Assert.AreEqual(program, new ProgramPathSearch(null, isWindows, _ => false).Find(program));

    [TestMethod]
    public void AbsoluteDirectoriesOf_OnWindows_TakesQuotedForwardSlashAndNetworkEntries() =>
        CollectionAssert.AreEqual(
            new[] { @"C:\Program Files\x", "D:/bin", @"\\host\share" },
            ProgramPathSearch.AbsoluteDirectoriesOf(@"""C:\Program Files\x""; D:/bin ;\\host\share", isWindows: true));

    [TestMethod]
    [DataRow("/", false, "/server")]
    [DataRow(@"C:\", true, @"C:\server.exe")]
    public void Find_DirectoryEndingInASeparator_AddsNoSecondOne(string path, bool isWindows, string expected) =>
        Assert.AreEqual(expected, new ProgramPathSearch(path, isWindows, _ => true).Find("server"));

    [TestMethod]
    public void Find_Null_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => Posix(null).Find(null!));

    [TestMethod]
    public void OfThisProcess_NameNoDirectoryHolds_IsNotFound() =>
        Assert.IsNull(ProgramPathSearch.OfThisProcess().Find("curl-test-program-that-does-not-exist"));

    private static ProgramPathSearch Posix(string? path, params string[] files) => new(path, isWindows: false, files.Contains);

    private static ProgramPathSearch Windows(string? path, params string[] files) => new(path, isWindows: true, files.Contains);
}

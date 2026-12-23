namespace Curl.Cli;

/// <summary>
/// Pins STD-561 (BL-7045): which paths curl 8.24.0 on Windows accepts as an existing file under
/// <c>--netrc-file</c> because they name the null device (measured 2026-12-23).
/// </summary>
[TestClass]
public sealed class WindowsNullDeviceTests
{
    [TestMethod]
    [DataRow("NUL")]
    [DataRow("nul:")]
    [DataRow("nul::")]
    [DataRow("nul.")]
    [DataRow("NUL  ")]
    [DataRow("NUL .")]
    [DataRow(@"\\.\NUL")]
    [DataRow(@"\\?\NUL")]
    [DataRow("//./nul")]
    [DataRow(@".\NUL")]
    [DataRow("there/NUL")]
    [DataRow(@"C:\there\nul")]
    public void IsNamedBy_SpellingCurlFinds_IsTrue(string path) =>
        Assert.IsTrue(WindowsNullDevice.IsNamedBy(path, Exists));

    [TestMethod]
    [DataRow("nul.txt")]
    [DataRow("nul:x")]
    [DataRow("NUL/x")]
    [DataRow("nosuch/NUL")]
    [DataRow(@"\\.\NUL:")]
    [DataRow("annul")]
    [DataRow("CON")]
    [DataRow("")]
    public void IsNamedBy_PathCurlDoesNotFind_IsFalse(string path) =>
        Assert.IsFalse(WindowsNullDevice.IsNamedBy(path, Exists));

    [TestMethod]
    public void PathExistsFollowingLinks_NullDeviceOnWindows_IsTrueWithoutReadingALink() =>
        Assert.IsTrue(CommandLineParser.PathExistsFollowingLinks("nul:", _ => throw new InvalidOperationException("read a link"), runsOnWindows: true));

    [TestMethod]
    public void PathExistsFollowingLinks_NullDeviceNameOffWindows_IsAnOrdinaryMissingFile() =>
        Assert.IsFalse(CommandLineParser.PathExistsFollowingLinks("nul:", _ => null, runsOnWindows: false));

    private static bool Exists(string directory) => directory is "./" or @".\" or "there/" or @"C:\there\";
}

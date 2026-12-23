namespace Curl.Core.Multipart;

[TestClass]
public sealed class WindowsNamedPipePathTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ForPlatform_APipePath_IsAPipeOnWindowsOnly(bool runsOnWindows) =>
        Assert.AreEqual(runsOnWindows, WindowsNamedPipePath.ForPlatform(runsOnWindows)(@"\\.\pipe\name"));

    [TestMethod]
    [DataRow(@"\\.\pipe\name")]
    [DataRow(@"\\?\PIPE\name")]
    [DataRow("//./pipe/a/b")]
    public void IsLocalPipe_LocalPipePath_IsTrue(string path) => Assert.IsTrue(WindowsNamedPipePath.IsLocalPipe(path));

    [TestMethod]
    [DataRow("NUL")]
    [DataRow(@"\\.\pipe\")]
    [DataRow(@"\\.\pipeline")]
    [DataRow(@"\\server\pipe\name")]
    [DataRow(@"C:\pipe\name")]
    public void IsLocalPipe_AnyOtherPath_IsFalse(string path) => Assert.IsFalse(WindowsNamedPipePath.IsLocalPipe(path));
}

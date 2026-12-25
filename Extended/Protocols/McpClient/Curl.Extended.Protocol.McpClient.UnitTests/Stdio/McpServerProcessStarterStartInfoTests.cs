namespace Curl.Extended.Protocol.McpClient.Stdio;

[TestClass]
public sealed class McpServerProcessStarterStartInfoTests
{
    [TestMethod]
    public void BuildStartInfo_RedirectsInputAndOutputWithoutAShell()
    {
        var startInfo = McpServerProcessStarter.BuildStartInfo("server", ["--a", "b c"], pipesStandardError: false);

        Assert.IsFalse(startInfo.UseShellExecute);
        Assert.IsTrue(startInfo.RedirectStandardInput);
        Assert.IsTrue(startInfo.RedirectStandardOutput);
        Assert.IsFalse(startInfo.RedirectStandardError);
        CollectionAssert.AreEqual(new[] { "--a", "b c" }, startInfo.ArgumentList.ToArray());
    }

    [TestMethod]
    public void BuildStartInfo_PipingStandardError_RedirectsIt() =>
        Assert.IsTrue(McpServerProcessStarter.BuildStartInfo("server", [], pipesStandardError: true).RedirectStandardError);

    [TestMethod]
    public void BuildStartInfo_BatchServer_QuotesEveryArgument()
    {
        var startInfo = McpServerProcessStarter.BuildStartInfo("mcpsrv.cmd", ["a=b", "a,b;c"], pipesStandardError: false);

        Assert.AreEqual("\"a=b\" \"a,b;c\"", startInfo.Arguments);
        Assert.IsEmpty(startInfo.ArgumentList);
    }
}
